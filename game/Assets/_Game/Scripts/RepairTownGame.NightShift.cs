using UnityEngine;

namespace RepairTown
{
    // Night shift, bought once per workshop in Manage: a pink "24 SAAT" neon sign goes up on the shop front and
    // glows after dusk, and repairs finished at night pay 25% more.
    public sealed partial class RepairTownGame
    {
        private static Material neonMaterial;
        private readonly GameObject[] nightSigns = new GameObject[4];
        private float currentDaylight = 1f;

        private static Material NeonMaterial()
        {
            if (neonMaterial == null) neonMaterial = NightMaterial(new Color(1f, 0.42f, 0.72f));
            return neonMaterial;
        }

        private void BuildNightSigns()
        {
            foreach (ShopRuntime shop in shops)
            {
                GameObject sign = new GameObject("Night shift sign");
                sign.transform.SetParent(shop.building.transform);
                Vector3 at = shop.center + new Vector3(3.55f, 2.35f, -2.62f);
                SoftCube("Neon backing", at, new Vector3(1.5f, 0.55f, 0.06f), Navy, sign.transform);
                GameObject tube = SoftCube("Neon frame", at + new Vector3(0f, 0f, -0.04f), new Vector3(1.4f, 0.45f, 0.02f), new Color(1f, 0.42f, 0.72f), sign.transform);
                tube.GetComponent<Renderer>().sharedMaterial = NeonMaterial();
                SoftCube("Neon inner", at + new Vector3(0f, 0f, -0.05f), new Vector3(1.28f, 0.33f, 0.02f), Navy, sign.transform);
                WorldText(sign.transform, at + new Vector3(0f, 0f, -0.08f), T("nightSign"), new Color(1f, 0.55f, 0.80f), 1.2f, 0.32f);
                Cylinder("Neon post", at + new Vector3(0.7f, -1.2f, 0.05f), new Vector3(0.05f, 1.2f, 0.05f), Navy, sign.transform);
                sign.SetActive(shop.state.nightShift);
                nightSigns[shop.index] = sign;
            }
        }

        private void BuyNightShift()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!shop.state.unlocked || shop.state.nightShift) return;
            if (!Spend(NightShiftRules.Cost(shop.stationCosts))) return;
            shop.state.nightShift = true;
            if (upgradesPanel != null && upgradesPanel.activeSelf) upgradePurchasesWhileOpen++;
            if (nightSigns[shop.index] != null) nightSigns[shop.index].SetActive(true);
            Celebrate();
            PlaySound(purchaseSound);
            Notice(T("nightBought"));
            Save();
            RefreshAll();
        }

        private void RefreshNightShiftUi()
        {
            if (!labels.TryGetValue("night", out UnityEngine.UI.Text label) || selectedShop < 0 || selectedShop >= shops.Length) return;
            ShopRuntime shop = shops[selectedShop];
            label.text = shop.state.nightShift
                ? T("nightOwned") + "\n" + T("nightBenefit")
                : T("nightShift") + "  " + NightShiftRules.Cost(shop.stationCosts) + " " + T("coins") + "\n" + T("nightBenefit");
            buttons["night"].interactable = shop.state.unlocked && !shop.state.nightShift && save.coins >= NightShiftRules.Cost(shop.stationCosts);
        }

        // Called from TickSky with the current glow (0 by day, 1 at night).
        private static void SetNeonGlow(float glow)
        {
            NeonMaterial().SetColor("_EmissionColor", new Color(1f, 0.30f, 0.62f) * (0.15f + 1.2f * glow));
        }
    }
}
