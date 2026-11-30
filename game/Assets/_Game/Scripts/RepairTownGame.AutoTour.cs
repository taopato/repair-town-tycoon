using System.Collections;
using System.IO;
using UnityEngine;

namespace RepairTown
{
    // Editor-only self test: when Logs/autotour.txt exists, Play mode walks through the v24 customisation
    // screens on its own and saves screenshots to Logs/autotour/, so a change can be checked without clicking.
    public sealed partial class RepairTownGame
    {
#if UNITY_EDITOR
        private static string TourDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/autotour"));
        private static string TourFlag => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/autotour.txt"));

        private void MaybeStartAutoTour()
        {
            if (!File.Exists(TourFlag)) return;
            string stage = File.ReadAllText(TourFlag).Trim();
            StartCoroutine(stage == "stage2" ? AutoTourAfterLayout() : AutoTour());
        }

        private void TourClosePanels()
        {
            if (string.IsNullOrEmpty(save.companyName)) save.companyName = "Çetintürk";
            foreach (GameObject panel in new[] { companyPanel, loginPanel, offlinePanel, upgradesPanel, cityPanel, designPanel, layoutPanel })
                if (panel != null) panel.SetActive(false);
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForSecondsRealtime(0.6f);
            Directory.CreateDirectory(TourDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(TourDir, name + ".png"));
            yield return new WaitForSecondsRealtime(0.4f);
            Debug.Log("[AutoTour] " + name);
        }

        private IEnumerator AutoTour()
        {
            if (Directory.Exists(TourDir)) foreach (string old in Directory.GetFiles(TourDir)) File.Delete(old);
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            save.coins = System.Math.Max(save.coins, 500000);
            save.diamonds = System.Math.Max(save.diamonds, 500);
            RefreshAll();
            yield return Shot("01-city");
            for (int shop = 0; shop < 2; shop++)
            {
                OpenDesign(shop);
                yield return new WaitForSecondsRealtime(1.2f);
                for (int tab = 0; tab < CustomizeRules.CategoryCount; tab++)
                {
                    designTab = tab;
                    designPreview = CustomizeRules.OptionCounts[tab] - 1 - (shop == 1 && tab > 1 ? 1 : 0);
                    RefreshDesign();
                    DesignAction();
                    if (tab == 0 || tab == 1 || tab == 3 || tab == 5) yield return Shot("0" + (2 + shop) + "-shop" + shop + "-tab" + tab);
                }
                CloseDesign();
            }
            cameraController.ZoomOut();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("04-city-decorated");
            upgradesPanel.SetActive(true);
            selectedShop = 0;
            RefreshAll();
            yield return Shot("05-manage-row");
            upgradesPanel.SetActive(false);
            OpenLayout();
            yield return Shot("06-layout");
            TapPlot(0);
            yield return Shot("07-layout-picked");
            TapPlot(4);
            yield return Shot("08-layout-swapped");
            File.WriteAllText(TourFlag, "stage2");
            ApplyLayout();
        }

        private IEnumerator AutoTourAfterLayout()
        {
            yield return new WaitForSecondsRealtime(5f);
            TourClosePanels();
            yield return Shot("09-after-layout");
            cameraController.ZoomToShop(shops[0].center);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("10-appliances-new-plot");
            // Put the town back as it was for the next run.
            save.plotOf = (int[])CustomizeRules.DefaultLayout.Clone();
            save.shopStyles = null;
            CustomizeRules.Normalize(save);
            Save();
            File.Delete(TourFlag);
            Debug.Log("[AutoTour] done");
        }
#else
        private void MaybeStartAutoTour() { }
#endif
    }
}
