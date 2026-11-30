using UnityEngine;

namespace RepairTown
{
    public sealed partial class RepairTownGame
    {
        private GameObject guidePointer;
        private readonly GameObject[,] actionPads = new GameObject[4, UstaRules.MaxBenches + 2];
        private readonly Vector3[,] actionPadPositions = new Vector3[4, UstaRules.MaxBenches + 2];
        private readonly int[] guideParts = new int[UstaRules.MaxBenches];
        private UstaGuideTarget currentGuide;

        private GameObject GuideModel(string asset, Transform parent, Vector3 position, Color color)
        {
            GameObject prefab = Resources.Load<GameObject>("GuideArt/" + asset);
            if (prefab == null) { Debug.LogError("Missing guide asset: " + asset); return null; }
            GameObject instance = Instantiate(prefab, position, Quaternion.identity, parent);
            instance.name = asset;
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = MaterialFor(color);
            return instance;
        }

        private void BuildUstaGuide()
        {
            Color dark = new Color(0.11f, 0.18f, 0.24f);
            guidePointer = GuideModel("GuideArrowRim", transform, Vector3.zero, dark);
            if (guidePointer != null)
            {
                GameObject face = GuideModel("GuideArrowFace", guidePointer.transform, Vector3.zero, new Color(1f, 0.79f, 0.19f));
                if (face != null) face.transform.localPosition = new Vector3(0f, 0f, 0.10f);
                guidePointer.SetActive(false);
            }
            foreach (ShopRuntime shop in shops)
            {
                PutActionPad(shop, 0, RackPoint(shop) + new Vector3(0f, 0f, -0.75f), "GuideBox", new Color(0.25f, 0.75f, 0.62f));
                PutActionPad(shop, 1, CashPoint(shop), "GuideCoin", new Color(1f, 0.73f, 0.20f));
                for (int i = 0; i < UstaRules.MaxBenches && i < shop.stations.Count; i++)
                    PutActionPad(shop, i + 2, BenchFront(shop, i), "GuideTool", new Color(0.25f, 0.72f, 0.91f));
            }
        }

        private void PutActionPad(ShopRuntime shop, int slot, Vector3 point, string icon, Color accent)
        {
            GameObject pad = GuideModel("GuidePadRim", shop.building.transform, point, accent);
            if (pad == null) return;
            GameObject face = GuideModel("GuidePadFace", pad.transform, point + new Vector3(0f, 0.008f, 0f), new Color(1f, 0.98f, 0.88f));
            if (face != null)
            {
                GameObject mark = GuideModel(icon, pad.transform, point + new Vector3(0f, 0.052f, 0f), new Color(0.11f, 0.18f, 0.24f));
                if (mark != null) mark.transform.localScale = Vector3.one;
            }
            pad.SetActive(false);
            actionPads[shop.index, slot] = pad;
            actionPadPositions[shop.index, slot] = point;
        }

        private void TickUstaGuide()
        {
            bool visible = ustaShop >= 0 && usta != null && usta.activeSelf && !AnyPanelOpen();
            int activeShop = visible ? ustaShop : -1;
            for (int s = 0; s < shops.Length; s++)
            for (int slot = 0; slot < UstaRules.MaxBenches + 2; slot++)
            {
                GameObject pad = actionPads[s, slot];
                if (pad == null) continue;
                bool show = s == activeShop && (slot < 2 || slot - 2 < shops[s].state.stations);
                if (pad.activeSelf != show) pad.SetActive(show);
                if (show)
                {
                    float near = Flat(ustaPosition, actionPadPositions[s, slot]);
                    float pop = near < 0.9f ? 1.13f : 1f;
                    pad.transform.localScale = Vector3.Lerp(pad.transform.localScale, Vector3.one * pop, Mathf.Min(1f, Time.deltaTime / 0.15f));
                }
            }
            if (guidePointer == null) return;
            if (!visible) { guidePointer.SetActive(false); currentGuide = new UstaGuideTarget { kind = UstaGuideKind.None, bench = -1 }; return; }
            ShopRuntime shop = shops[ustaShop];
            for (int i = 0; i < UstaRules.MaxBenches; i++) guideParts[i] = save.benchParts[UstaRules.Slot(ustaShop, i)];
            currentGuide = UstaGuideRules.Choose(!save.managers[ustaShop] && save.tills[ustaShop] > 0,
                ustaBoxes.Count, guideParts, shop.state.stations);
            if (currentGuide.kind == UstaGuideKind.None) { guidePointer.SetActive(false); return; }
            int targetSlot = currentGuide.kind == UstaGuideKind.Cash ? 1 : currentGuide.kind == UstaGuideKind.Rack ? 0 : currentGuide.bench + 2;
            Vector3 point = actionPadPositions[ustaShop, targetSlot] + new Vector3(0f, 2.30f + 0.25f * Mathf.Sin(Time.time * Mathf.PI * 4f), 0f);
            guidePointer.transform.position = point;
            Camera sceneCamera = Camera.main;
            if (sceneCamera != null) guidePointer.transform.rotation = Quaternion.LookRotation(sceneCamera.transform.position - point);
            if (!guidePointer.activeSelf) guidePointer.SetActive(true);
        }
    }
}
