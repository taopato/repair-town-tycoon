using System;
using UnityEngine;

namespace RepairTown
{
    // Screenshot flags for tools/Capture-Screens.ps1 (Windows test build, never saves):
    //   --shot <name>        file name in Artifacts/Screenshots
    //   --open <panel>       shop | chest | friends | lucky | match | building | workers | company | rewards | store | upgrades | settings | goals | city
    //   --focus-shop <0-3>   zoom into that workshop
    public sealed partial class RepairTownGame
    {
        private static string ArgAfter(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, flag);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private static string ShotName() { return ArgAfter("--shot"); }

        private static bool ScreenshotFlags() { return ArgAfter("--open") != null || ArgAfter("--focus-shop") != null || ArgAfter("--shot") != null; }

        private void FocusForScreenshot()
        {
            if (!int.TryParse(ArgAfter("--focus-shop"), out int index) || index < 0 || index >= shops.Length) return;
            selectedShop = index;
            cameraController.ZoomToShop(ShopCenter(index));
            cameraController.Snap();
        }

        private void OpenForScreenshot()
        {
            switch (ArgAfter("--open"))
            {
                case "shop": OpenShopPanel(); break;
                case "friends": OpenFriendsPanel(); break;
                case "lucky": OpenLuckyChests(); break;
                case "match": OpenPartsMatch(); break;
                case "building":
                    save.phones.unlocked = true;
                    StartConstruction(1, BuildRules.Opening, BuildRules.OpeningSeconds(1));
                    selectedShop = 1;
                    cameraController.ZoomToShop(ShopCenter(1));
                    cameraController.Snap();
                    break;
                case "chest": RevealChest(BoxRules.Gold); break;
                case "workers": OpenWorkers(); break;
                case "company": OpenCompanyPanel(); break;
                case "rewards": ToggleRewards(); break;
                case "store": OpenStore(); break;
                case "upgrades": ToggleUpgrades(); break;
                case "settings": ToggleSettings(); break;
                case "goals": ToggleGoalsPanel(); break;
                case "city": ToggleCityPanel(); break;
            }
        }
    }
}
