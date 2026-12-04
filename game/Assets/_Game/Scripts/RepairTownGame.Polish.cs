using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RepairTown
{
    // v8 polish: shop decoration levels, "something to buy" pulses on the HUD, and an automatic
    // low-graphics mode for phones that cannot hold 40 FPS.
    public sealed partial class RepairTownGame
    {
        private static readonly Color Parquet = new Color(0.72f, 0.52f, 0.34f);
        private static readonly Color ParquetDark = new Color(0.62f, 0.43f, 0.28f);
        private static readonly Color Brass = new Color(0.86f, 0.68f, 0.30f);
        private float perfClock;
        private int perfFrames;

        // ---------- decoration ----------

        private void BuildShopDecor(ShopRuntime shop)
        {
            Vector3 c = shop.center;
            Transform parent = shop.building.transform;
            shop.decor = new GameObject[DecorRules.MaxLevel];
            for (int level = 0; level < DecorRules.MaxLevel; level++)
            {
                shop.decor[level] = new GameObject("Decor level " + (level + 1));
                shop.decor[level].transform.SetParent(parent, false);
            }
            // Level 1: hanging plants over the aisle and a round rug in front of the benches.
            Transform green = shop.decor[0].transform;
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -1.35f : 1.35f;
                Cylinder("Decor plant cord", c + new Vector3(x, 3.05f, -0.6f), new Vector3(0.02f, 0.25f, 0.02f), Navy, green);
                PlaceSizedModel("KenneyFurniture/plantSmall1", "Decor hanging plant", c + new Vector3(x, 2.55f, -0.6f), new Vector3(0.45f, 0.6f, 0.45f), side * 40f, green);
            }
            PlaceSizedModel("KenneyFurniture/rugRounded", "Decor rug", c + new Vector3(0f, 0.2f, -1.1f), new Vector3(2.2f, 0.03f, 1.0f), 0f, green, false, 0.196f);
            // Level 2: wooden parquet across the whole floor and a brass edge at the shop front.
            Transform floor = shop.decor[1].transform;
            for (int row = 0; row < 11; row++)
                SoftCube("Decor parquet", c + new Vector3(0f, 0.192f, -2.15f + row * 0.6f), new Vector3(8.6f, 0.004f, 0.58f), row % 2 == 0 ? Parquet : ParquetDark, floor);
            SoftCube("Decor brass edge", c + new Vector3(0f, 0.21f, -2.55f), new Vector3(8.8f, 0.03f, 0.08f), Brass, floor);
            // Level 3: ceiling fan, a pendant over the middle bench and the company logo on the facade.
            Transform lights = shop.decor[2].transform;
            PlaceSizedModel("KenneyFurniture/ceilingFan", "Decor ceiling fan", c + new Vector3(0f, 3.05f, -0.6f), new Vector3(1.2f, 0.35f, 1.2f), 0f, lights);
            PlaceSizedModel("KenneyFurniture/lampSquareCeiling", "Decor pendant", c + new Vector3(0f, 2.85f, 1.45f), new Vector3(0.6f, 0.45f, 0.6f), 0f, lights);
            Sphere("Decor logo rim", c + new Vector3(2.9f, 2.95f, 3.86f), new Vector3(0.66f, 0.66f, 0.05f), Brass, lights);
            shop.decorLogo = Sphere("Decor logo", c + new Vector3(2.9f, 2.95f, 3.82f), new Vector3(0.55f, 0.55f, 0.05f), LogoColors[Mathf.Clamp(save.logoColor, 0, LogoColors.Length - 1)], lights).GetComponentInChildren<Renderer>();
            ShowDecor(shop);
        }

        private static void ShowDecor(ShopRuntime shop)
        {
            if (shop.decor == null) return;
            for (int level = 0; level < shop.decor.Length; level++) shop.decor[level].SetActive(level < shop.state.decorLevel);
            // The parquet of level 2 replaces the tile joints of the phone, computer and bicycle shops.
            Transform joints = shop.building.transform.Find("Interior identity/Floor joints");
            if (joints != null) joints.gameObject.SetActive(shop.state.decorLevel < 2);
        }

        private void BuyDecor()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!shop.state.unlocked || shop.state.decorLevel >= DecorRules.MaxLevel) return;
            if (!Spend(DecorRules.Cost(shop.stationCosts, shop.state.decorLevel))) return;
            shop.state.decorLevel++;
            if (upgradesPanel != null && upgradesPanel.activeSelf) upgradePurchasesWhileOpen++;
            ShowDecor(shop);
            Celebrate();
            PlaySound(purchaseSound);
            Notice(T("decorDone") + " " + T("decorName" + (shop.state.decorLevel - 1)));
            Save();
            RefreshAll();
        }

        private void RefreshDecorUi()
        {
            if (!buttons.ContainsKey("decor") || shops == null) return;
            ShopRuntime shop = shops[selectedShop];
            int level = shop.state.decorLevel;
            long cost = DecorRules.Cost(shop.stationCosts, level);
            labels["decor"].text = level >= DecorRules.MaxLevel
                ? T("decorRow") + "  " + T("max")
                : T("decorRow") + " " + (level + 1) + "/" + DecorRules.MaxLevel + "  " + cost.ToString("N0") + " " + T("coins") + "\n" + T("decorName" + level) + " · " + T("decorBenefit");
            buttons["decor"].interactable = shop.state.unlocked && level < DecorRules.MaxLevel && save.coins >= cost;
        }

        // ---------- "something to buy" pulses ----------

        // A pulsing button gets its own canvas so only that small canvas is rebuilt every frame.
        private static void Pulse(Button button, bool on)
        {
            if (button == null) return;
            if (on && button.GetComponent<Canvas>() == null)
            {
                button.gameObject.AddComponent<Canvas>();
                button.gameObject.AddComponent<GraphicRaycaster>();
            }
            float scale = on ? 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
            if (Mathf.Abs(button.transform.localScale.x - scale) > 0.001f) button.transform.localScale = Vector3.one * scale;
        }

        private void TickHints()
        {
            if (upgradesPanel == null || shops == null) return;
            bool blocked = upgradesPanel.activeSelf || workerPanel.activeSelf || settingsPanel.activeSelf || MonetizationPanelOpen();
            bool affordable = buttons["station"].interactable || buttons["speed"].interactable || buttons["queue"].interactable
                || buttons["phone"].interactable || (buttons.ContainsKey("decor") && buttons["decor"].interactable);
            buttons.TryGetValue(UsePortraitLayout ? "mobileManage" : "upgrades", out Button manage);
            Pulse(manage, !blocked && affordable);
            buttons.TryGetValue("mobileRewards", out Button rewards);
            Pulse(rewards, !blocked && !rewardsPanel.activeSelf && MiniGameRules.FreePlaysLeft(save, DateTime.UtcNow) > 0);
            if (!TutorialActive && affordable && !blocked && !save.hintManageShown)
            {
                save.hintManageShown = true;
                Notice(T("hintManage"));
                MarkSaveDirty();
            }
        }

        // ---------- automatic low graphics ----------

        // Measures FPS after a warm-up; below 40 it switches to light settings for a day.
        private void TickPerformance()
        {
            if (Application.isEditor || !Application.isMobilePlatform || smokeMode || renderMode) return;
            if (save.lowGraphicsUntilUtcTicks > DateTime.UtcNow.Ticks || Time.realtimeSinceStartup < 15f) return;
            perfFrames++;
            perfClock += Time.unscaledDeltaTime;
            if (perfClock < 10f) return;
            float fps = perfFrames / perfClock;
            perfFrames = 0;
            perfClock = 0f;
            if (fps >= 40f) return;
            Debug.Log("[Grafik] Ortalama " + fps.ToString("0") + " FPS; düşük grafik moduna geçildi");
            save.lowGraphicsUntilUtcTicks = DateTime.UtcNow.AddDays(1).Ticks;
            MarkSaveDirty();
            ApplyGraphicsQuality();
        }

        private void ApplyGraphicsQuality()
        {
            if (save.lowGraphicsUntilUtcTicks <= DateTime.UtcNow.Ticks || Application.isEditor) return;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.msaaSampleCount = 1;
                urp.renderScale = Mathf.Min(urp.renderScale, 0.8f);
            }
            Light sun = FindAnyObjectByType<Light>();
            if (sun != null) sun.shadows = LightShadows.None;
            SetAmbientOcclusion(false);
            // Half the townspeople stop coming back once they leave.
            for (int i = 1; i < walkers.Count; i += 2) walkers[i].retired = true;
        }
    }
}
