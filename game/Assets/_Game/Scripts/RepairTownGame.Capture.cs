using System;
using UnityEngine;

namespace RepairTown
{
    // Screenshot flags for tools/Capture-Screens.ps1 (Windows test build, never saves):
    //   --shot <name>        file name in Artifacts/Screenshots
    //   --open <panel>       shop | chest | friends | lucky | match | building | workers | till | hourglass | resale | refit | store | city | upgrades | company | rewards | store | upgrades | settings | goals | city
    //   --focus-shop <0-3>   zoom into that workshop
    public sealed partial class RepairTownGame
    {
        private bool storeShowcaseMode;

        private System.Collections.IEnumerator RunStoreShowcase()
        {
            string folder = System.IO.Path.Combine(Environment.CurrentDirectory, "Artifacts", "Screenshots", "store-" + save.language + (ArgAfter("--capture-size") != null ? "-" + ArgAfter("--capture-size") : ""));
            System.IO.Directory.CreateDirectory(folder);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameCamera;
            canvas.planeDistance = 1f;
            save.coins = 12580;
            save.diamonds = 27;
            save.shiftReputation = 15;
            save.hintManageShown = true;
            save.companyName = "Repair Town";
            foreach (ShopRuntime shop in shops)
            {
                shop.state.unlocked = true;
                shop.state.masteryLevel = 4;
                ShopStyleSave style = StyleOf(shop.index);
                style.themesOwned = 15;
                style.theme = 1 + shop.index % 3;
                style.accent = shop.index;
                ApplyConstructionState(shop.index, false);
                ApplySavedTheme(shop);
                for (int i = 0; i < 3; i++)
                {
                    int count = customers.Count;
                    Spawn(shop);
                    if (customers.Count == count) break;
                    CustomerAgent customer = customers[customers.Count - 1];
                    customer.PlaceAt(shop.queuePoints[shop.queue.Count - 1]);
                    customer.phase = CustomerPhase.Queued;
                }
                AssignStations(shop);
            }

            selectedShop = 0;
            cameraController.ZoomToShop(shops[0].center);
            cameraController.Snap();
            RefreshAll();
            yield return new WaitForSecondsRealtime(0.7f);
            yield return new WaitForEndOfFrame();
            bool all = CaptureFrame(System.IO.Path.Combine(folder, "01-workshop.png"));
            cameraController.ZoomOut();
            cameraController.TargetX = Mathf.Lerp(shops[0].center.x, shops[1].center.x, 0.65f);
            cameraController.TargetZ = 1.7f;
            cameraController.Snap();
            yield return new WaitForEndOfFrame();
            all &= CaptureFrame(System.IO.Path.Combine(folder, "02-town.png"));
            OpenDesign(1);
            cameraController.Snap();
            yield return new WaitForEndOfFrame();
            all &= CaptureFrame(System.IO.Path.Combine(folder, "03-themes.png"));
            CloseDesign();
            OpenArcadeCorner();
            yield return new WaitForEndOfFrame();
            all &= CaptureFrame(System.IO.Path.Combine(folder, "04-workshop-corner.png"));
            OpenMiniGame();
            BeginMiniRun();
            yield return new WaitForSecondsRealtime(0.45f);
            yield return new WaitForEndOfFrame();
            all &= CaptureFrame(System.IO.Path.Combine(folder, "05-master-wheel.png"));
            miniGamePanel.SetActive(false);
            miniRunning = false;
            OpenConveyor();
            BeginConveyor();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForEndOfFrame();
            all &= CaptureFrame(System.IO.Path.Combine(folder, "06-conveyor.png"));
            bool portrait = Screen.height > Screen.width;
            Debug.Log((all && portrait ? "PASS" : "FAIL") + " store-showcase: six frames, " + Screen.width + "x" + Screen.height);
            Application.Quit(all && portrait ? 0 : 1);
        }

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
                case "feature": canvas.gameObject.SetActive(false); break;
                case "shop": OpenShopPanel(); break;
                case "featuresStore": OpenShopPanel(); break;
                case "design": OpenDesign(selectedShop); break;
                case "friends": OpenFriendsPanel(); break;
                case "friendSafety":
                    OpenFriendActions(new FriendInfo { playerId = "render-fixture", name = "RT-54A6FE" });
                    break;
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
                case "companyLogo":
                    OpenCompanyPanel();
                    if (!companyWasSet) CloseCompanyPanel();
                    companyAdvanced = true;
                    companyTab = 2;
                    ChooseCompanyTemplate(4);
                    break;
                case "rewards": ToggleRewards(); break;
                case "store": OpenStore(); break;
                case "upgrades": ToggleUpgrades(); break;
                case "nextStepReady":
                    save.applianceJobs = 3;
                    save.coins = 110;
                    break;
                case "nextStepManage":
                    save.applianceJobs = 3;
                    save.appliances.stations = 2;
                    save.appliances.speedLevel = 1;
                    save.coins = 190;
                    ToggleUpgrades();
                    break;
                case "upgradesBusiness": ToggleUpgrades(); SelectUpgradePage(1); break;
                case "settings": ToggleSettings(); break;
                case "exit": OpenExitPanel(); break;
                case "support": ToggleSettings(); OpenSupportPanel(); break;
                case "supportWipe": ToggleSettings(); OpenSupportPanel(); RequestProgressWipe(); break;
                case "campaigns": OpenCampaignPanel(); break;
                case "goals": ToggleGoalsPanel(); break;
                case "city": ToggleCityPanel(); break;
                case "accountPrivacy": OpenPrivacy(); break;
                case "accountDeletionConfirm":
                    save.friendToken = new string('0', 64); // Render fixture only. No request is sent.
                    OpenPrivacy();
                    RequestAccountDeletion();
                    break;
                case "hourglass": ToggleSkipTray(); break;
                case "quickfix": OpenMiniGame(); BeginMiniRun(); break;
                case "courier":
                    cameraController.ZoomToShop(shops[0].center);
                    cameraController.Snap();
                    ShowCourierPackage();
                    break;
                case "login": OpenLoginCalendar(); break;
                case "move": moveCityPanel.SetActive(true); RefreshAll(); break;
                case "district": Notice(DistrictSpecialtyText(save.cityIndex)); break;
                case "diamondChest": RevealChest(BoxRules.Diamond); break;
                case "resale":
                case "resale2":
                    int resaleStore = ArgAfter("--open") == "resale2" ? 1 : 0;
                    ResaleStoreSave shown = resaleStore == 0 ? save.city.electronics : save.city.furnishings;
                    if (!shown.unlocked) { shown.unlocked = true; shown.shelves = 2; shown.storage = 2; shown.sales = 1; RefreshResaleStoreVisual(resaleStore); }
                    GoToResaleStore(resaleStore);
                    cameraController.Snap();
                    break;
                case "resaleCard":
                    if (!save.city.electronics.unlocked) { save.city.electronics.unlocked = true; save.city.electronics.shelves = 2; save.city.electronics.storage = 2; save.city.electronics.sales = 1; RefreshResaleStoreVisual(0); }
                    FocusResaleStore(0);
                    cameraController.ZoomToShop(ResaleCenter(0));
                    cameraController.Snap();
                    break;
                case "refitall":
                    // Every workshop refitting at once: only the selected one may show the full card.
                    for (int i = 0; i < shops.Length; i++)
                    {
                        shops[i].state.unlocked = true;
                        StartConstruction(i, BuildRules.LevelUp, 90 + i * 45);
                    }
                    selectedShop = 0;
                    break;
                case "refit":
                    StartConstruction(0, BuildRules.LevelUp, 90);
                    selectedShop = 0;
                    cameraController.ZoomToShop(ShopCenter(0));
                    cameraController.Snap();
                    break;
            }
        }
    }
}
