using System;
using System.Collections.Generic;
using UnityEngine;
#if RT_IAP
using UnityEngine.Purchasing;
#endif

namespace RepairTown
{
    // In-app purchases through Unity IAP 5 when the package is installed (RT_IAP);
    // otherwise a simulated store in the editor, development and desktop builds, and no store in release phone builds.
    public sealed class PurchaseService : MonoBehaviour
    {
        public static PurchaseService Instance { get; private set; }

        // productId, orderId: a new purchase to pay out.
        private Action<string, string> granted;
        // productId: a non-consumable found in the store's purchase history.
        private Action<string> restored;
        // Text key for the game to show: purchaseFailed, purchasePending, restoreDone, restoreFailed.
        private Action<string> message;
        private bool simulated;
        private bool ready;

        public static bool Ready { get { return Instance != null && Instance.ready; } }

        public static PurchaseService Create(bool simulatedForTests, Action<string, string> granted, Action<string> restored, Action<string> message)
        {
            if (Instance != null)
            {
                Instance.granted = granted;
                Instance.restored = restored;
                Instance.message = message;
                return Instance;
            }
            GameObject host = new GameObject("Purchase service");
            DontDestroyOnLoad(host);
            Instance = host.AddComponent<PurchaseService>();
            Instance.granted = granted;
            Instance.restored = restored;
            Instance.message = message;
#if RT_IAP
            // Real stores exist on phones; the editor uses Unity's fake store; desktop test players use the simulation.
            Instance.simulated = simulatedForTests || !(Application.isMobilePlatform || Application.isEditor);
#else
            Instance.simulated = simulatedForTests || Application.isEditor || Debug.isDebugBuild || !Application.isMobilePlatform;
#endif
            if (Instance.simulated) Instance.ready = true;
            else Instance.ConnectStore();
            return Instance;
        }

        public static string PriceText(string productId)
        {
            if (!Ready) return "…";
            return Instance.simulated ? "TEST" : Instance.StorePrice(productId);
        }

        public static void Buy(string productId)
        {
            if (!Ready) return;
            if (Instance.simulated)
            {
                Instance.granted(productId, "simulated-" + Guid.NewGuid().ToString("N"));
                return;
            }
            Instance.StoreBuy(productId);
        }

        public static void Restore()
        {
            if (!Ready) return;
            if (Instance.simulated) { Instance.message("restoreDone"); return; }
            Instance.StoreRestore();
        }

#if RT_IAP
        private StoreController store;

        private async void ConnectStore()
        {
            try { store = UnityIAPServices.StoreController(); }
            catch (Exception error) { Debug.LogWarning("[IAP] Store unavailable: " + error.Message); return; }
            store.ProcessPendingOrdersOnPurchasesFetched(true);
            store.OnPurchasePending += OnPurchasePending;
            store.OnPurchaseFailed += order =>
            {
                if (order.FailureReason != PurchaseFailureReason.UserCancelled) message("purchaseFailed");
            };
            store.OnPurchaseDeferred += order => message("purchasePending");
            store.OnProductsFetched += products => { ready = true; store.FetchPurchases(); };
            store.OnProductsFetchFailed += failure => Debug.LogWarning("[IAP] Product fetch failed");
            store.OnPurchasesFetched += OnPurchasesFetched;
            store.OnStoreDisconnected += failure => { ready = false; Debug.LogWarning("[IAP] Store disconnected: " + failure.message); };
            try
            {
                await store.Connect();
            }
            catch (Exception error)
            {
                Debug.LogWarning("[IAP] Store connection failed: " + error.Message);
                return;
            }
            store.FetchProducts(new List<ProductDefinition>
            {
                new ProductDefinition(MonetizationRules.RemoveAds, ProductType.NonConsumable),
                new ProductDefinition(MonetizationRules.StarterPack, ProductType.NonConsumable),
                new ProductDefinition(MonetizationRules.Gems50, ProductType.Consumable),
                new ProductDefinition(MonetizationRules.Gems300, ProductType.Consumable),
                new ProductDefinition(MonetizationRules.Gems1000, ProductType.Consumable),
                new ProductDefinition(MonetizationRules.GoldSmall, ProductType.Consumable),
                new ProductDefinition(MonetizationRules.GoldBig, ProductType.Consumable),
                new ProductDefinition(MonetizationRules.ChestBundle, ProductType.Consumable),
            });
        }

        private void OnPurchasePending(PendingOrder order)
        {
            // Pay out first, then confirm; the order id in the save stops a repeat payout if confirmation is retried.
            foreach (CartItem item in order.CartOrdered.Items())
                granted(item.Product.definition.id, order.Info.TransactionID);
            store.ConfirmPurchase(order);
        }

        private void OnPurchasesFetched(Orders orders)
        {
            foreach (ConfirmedOrder order in orders.ConfirmedOrders)
                foreach (CartItem item in order.CartOrdered.Items())
                    if (MonetizationRules.IsNonConsumable(item.Product.definition.id)) restored(item.Product.definition.id);
        }

        private string StorePrice(string productId)
        {
            Product product = store.GetProductById(productId);
            if (product == null || product.metadata == null || !product.availableToPurchase) return "—";
            return product.metadata.localizedPriceString;
        }

        private void StoreBuy(string productId)
        {
            Product product = store.GetProductById(productId);
            if (product == null || !product.availableToPurchase) { message("purchaseFailed"); return; }
            store.PurchaseProduct(productId);
        }

        private void StoreRestore()
        {
            if (Application.platform == RuntimePlatform.IPhonePlayer)
            {
                store.RestoreTransactions((ok, error) => message(ok ? "restoreDone" : "restoreFailed"));
                return;
            }
            store.FetchPurchases();
            message("restoreDone");
        }
#else
        private void ConnectStore() { }
        private string StorePrice(string productId) { return "—"; }
        private void StoreBuy(string productId) { }
        private void StoreRestore() { }
#endif
    }
}
