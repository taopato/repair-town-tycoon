using System.Collections;
using UnityEngine;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private readonly GameObject[,] stationPurchasePads = new GameObject[4, 3];
        private readonly TextMesh[,] stationPurchasePrices = new TextMesh[4, 3];
        private readonly Vector3[,] stationPurchasePoints = new Vector3[4, 3];
        private readonly GameObject[,] paymentCoins = new GameObject[4, 3];
        private readonly Vector3[,] paymentCoinStarts = new Vector3[4, 3];
        private readonly float[,] paymentCoinTimes = new float[4, 3];
        private float nextPadHud;

        private void BuildPurchasePads()
        {
            foreach (ShopRuntime shop in shops)
            {
                PurchasePadRules.Normalize(shop.state);
                for (int i = 1; i < MaxStations; i++)
                {
                    int slot = i - 1;
                    Vector3 p = BenchFront(shop, i) + new Vector3(0f, 0.27f, -0.12f);
                    GameObject root = GuideModel("GuidePadRim", shop.building.transform, p, new Color(0.93f, 0.59f, 0.20f));
                    if (root == null) continue;
                    root.name = "Station purchase pad " + (i + 1);
                    root.transform.localScale = new Vector3(1.28f, 1f, 1.05f);
                    GuideModel("GuidePadFace", root.transform, p + new Vector3(0f, 0.01f, 0f), new Color(0.98f, 0.93f, 0.74f));
                    GuideModel("GuideCoin", root.transform, p + new Vector3(0f, 0.06f, 0f), new Color(0.98f, 0.69f, 0.14f));
                    GuideModel("PurchaseDashes", root.transform, p + new Vector3(0f, 0.07f, 0f), new Color(0.10f, 0.20f, 0.28f));
                    GameObject priceObject = new GameObject("Station price", typeof(TextMesh));
                    priceObject.transform.SetParent(root.transform, false);
                    priceObject.transform.position = p + new Vector3(0f, 1.24f, 0f);
                    TextMesh text = priceObject.GetComponent<TextMesh>();
                    text.font = headlineFont;
                    text.fontSize = 48;
                    text.characterSize = 0.13f;
                    text.anchor = TextAnchor.MiddleCenter;
                    text.alignment = TextAlignment.Center;
                    text.color = Color.white;
                    if (headlineFont != null) priceObject.GetComponent<MeshRenderer>().sharedMaterial = headlineFont.material;
                    OutlinedText.Add(text, new Color(0.09f, 0.16f, 0.23f), 0.07f);
                    stationPurchasePads[shop.index, slot] = root;
                    stationPurchasePrices[shop.index, slot] = text;
                    stationPurchasePoints[shop.index, slot] = p;
                    BuildPaymentCoin(shop, slot, p);
                    root.SetActive(false);
                }
                Vector3 rackPoint = RackPoint(shop) + new Vector3(-1.25f, 0f, -0.72f);
                GameObject rackPad = GuideModel("GuidePadRim", shop.building.transform, rackPoint, new Color(0.23f, 0.64f, 0.85f));
                if (rackPad == null) continue;
                rackPad.name = "Rack capacity purchase pad";
                GuideModel("GuidePadFace", rackPad.transform, rackPoint + new Vector3(0f, 0.01f, 0f), new Color(0.88f, 0.97f, 1f));
                GuideModel("GuideBox", rackPad.transform, rackPoint + new Vector3(0f, 0.06f, 0f), new Color(0.17f, 0.43f, 0.65f));
                GuideModel("PurchaseDashes", rackPad.transform, rackPoint + new Vector3(0f, 0.07f, 0f), new Color(0.10f, 0.20f, 0.28f));
                GameObject rackPriceObject = new GameObject("Rack capacity price", typeof(TextMesh));
                rackPriceObject.transform.SetParent(rackPad.transform, false);
                rackPriceObject.transform.position = rackPoint + new Vector3(0f, 1.24f, 0f);
                TextMesh rackText = rackPriceObject.GetComponent<TextMesh>();
                rackText.font = headlineFont;
                rackText.fontSize = 48;
                rackText.characterSize = 0.095f;
                rackText.anchor = TextAnchor.MiddleCenter;
                rackText.alignment = TextAlignment.Center;
                rackText.color = Color.white;
                if (headlineFont != null) rackPriceObject.GetComponent<MeshRenderer>().sharedMaterial = headlineFont.material;
                OutlinedText.Add(rackText, new Color(0.09f, 0.16f, 0.23f), 0.07f);
                stationPurchasePads[shop.index, 2] = rackPad;
                stationPurchasePrices[shop.index, 2] = rackText;
                stationPurchasePoints[shop.index, 2] = rackPoint;
                BuildPaymentCoin(shop, 2, rackPoint);
                rackPad.SetActive(false);
            }
        }

        private void BuildPaymentCoin(ShopRuntime shop, int slot, Vector3 point)
        {
            GameObject coin = GuideModel("GuideCoin", shop.building.transform, point, new Color(1f, 0.78f, 0.17f));
            if (coin == null) return;
            coin.name = "Flying purchase coin";
            coin.transform.localScale = Vector3.one * 0.55f;
            coin.SetActive(false);
            paymentCoins[shop.index, slot] = coin;
        }

        private void TickPurchasePads(float dt)
        {
            if (shops == null || !ustaBuilt) return;
            TickPaymentCoins();
            bool canUse = ustaShop >= 0 && usta != null && usta.activeSelf && !AnyPanelOpen();
            for (int s = 0; s < shops.Length; s++)
            for (int slot = 0; slot < 3; slot++)
            {
                GameObject pad = stationPurchasePads[s, slot];
                if (pad == null) continue;
                bool show = canUse && s == ustaShop && shops[s].state.unlocked
                    && (slot == 2 ? shops[s].state.rackLevel < 3 : shops[s].state.stations == slot + 1);
                if (pad.activeSelf != show) pad.SetActive(show);
                if (!show) continue;
                ShopRuntime shop = shops[s];
                long price = slot == 2 ? PurchasePadRules.RackPrice(shop.stationCosts[0], shop.state.rackLevel) : shop.stationCosts[slot];
                long remaining = PurchasePadRules.Remaining(price, shop.state.padPaid[slot]);
                string priceText = slot == 2 ? "+2  " + remaining.ToString("N0") : remaining.ToString("N0");
                if (stationPurchasePrices[s, slot].text != priceText) stationPurchasePrices[s, slot].text = priceText;
                TextMesh label = stationPurchasePrices[s, slot];
                if (Camera.main != null) label.transform.rotation = Quaternion.LookRotation(label.transform.position - Camera.main.transform.position);
                bool near = Flat(ustaPosition, stationPurchasePoints[s, slot]) < 0.85f;
                pad.transform.localScale = Vector3.Lerp(pad.transform.localScale, new Vector3(near ? 1.42f : 1.28f, 1f, near ? 1.16f : 1.05f), Mathf.Min(1f, dt / 0.15f));
                if (!near || remaining == 0) continue;
                long charge = PurchasePadRules.TickCharge(price, shop.state.padPaid[slot], save.coins, dt);
                if (charge <= 0) continue;
                save.coins -= charge;
                shop.state.padPaid[slot] += charge;
                MarkSaveDirty();
                if (paymentCoins[s, slot] != null && !paymentCoins[s, slot].activeSelf)
                {
                    paymentCoinStarts[s, slot] = ustaPosition + new Vector3(0f, 1.1f, 0f);
                    paymentCoinTimes[s, slot] = Time.time;
                    paymentCoins[s, slot].SetActive(true);
                }
                if (Time.time >= nextPadHud) { nextPadHud = Time.time + 0.20f; RefreshAll(); }
                if (shop.state.padPaid[slot] < price) continue;
                if (slot == 2)
                {
                    shop.state.rackLevel++;
                    shop.state.padPaid[2] = 0;
                    PlaySound(purchaseSound);
                    Save();
                    RefreshAll();
                }
                else
                {
                    if (ShopController.AddStation(save, shop.state, shop.stationCosts, MaxStations) != ShopController.Result.Success) continue;
                    CompleteStationPurchase(shop);
                    Puff(shop.index, shop.stations[slot + 1].position + new Vector3(0f, 0.5f, 0f));
                    StartCoroutine(StationBuildPop(shop, slot + 2));
                }
                Celebrate();
                pad.SetActive(false);
            }
        }

        private void TickPaymentCoins()
        {
            for (int s = 0; s < 4; s++)
            for (int slot = 0; slot < 3; slot++)
            {
                GameObject coin = paymentCoins[s, slot];
                if (coin == null || !coin.activeSelf) continue;
                float t = Mathf.Clamp01((Time.time - paymentCoinTimes[s, slot]) / 0.24f);
                Vector3 end = stationPurchasePoints[s, slot] + new Vector3(0f, 0.15f, 0f);
                coin.transform.position = Vector3.Lerp(paymentCoinStarts[s, slot], end, t) + Vector3.up * (0.38f * Mathf.Sin(t * Mathf.PI));
                coin.transform.Rotate(Vector3.up, Time.deltaTime * 460f, Space.World);
                if (t >= 1f) coin.SetActive(false);
            }
        }

        private IEnumerator StationBuildPop(ShopRuntime shop, int stationNumber)
        {
            Transform built = shop.building.transform.Find(shop.titleKey + " station " + stationNumber);
            if (built == null) yield break;
            float elapsed = 0f;
            while (elapsed < 0.36f)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / 0.36f);
                float size = t < 0.65f ? Mathf.Lerp(0.08f, 1.14f, t / 0.65f) : Mathf.Lerp(1.14f, 1f, (t - 0.65f) / 0.35f);
                built.localScale = Vector3.one * size;
                yield return null;
            }
            built.localScale = Vector3.one;
        }
    }
}
