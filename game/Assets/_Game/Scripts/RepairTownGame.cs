using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RepairTown
{
    public sealed partial class RepairTownGame : MonoBehaviour
    {
        private const string SaveFileName = "repair-town-v1.json";
        private const int MaxStations = 3;
        private const int MaxWorkers = 5;
        private const int MaxCustomers = 30;
        private const int MaxQueueLevel = 2;
        private const int MaxOfflineSeconds = EconomyRules.MaxOfflineSeconds;
        private const float MoveSpeed = 2.8f;
        private const float MaxYieldSeconds = 1.5f;
        private static readonly int[] MissionRewards = EconomyRules.MissionRewards;

        private enum ItemKind { Toaster, Fan, Phone, Laptop, Microwave, Blender, Washer, FridgeSmall, FridgeLarge, TelevisionAntenna, TelevisionModern, TelevisionVintage, Radio, Monitor, PhonePro, BicycleCity, BicycleSport, Tablet, Smartwatch, GameConsole, Speaker, Vacuum, Scooter }
        private static readonly ItemKind[] ApplianceItems = { ItemKind.Toaster, ItemKind.Toaster, ItemKind.Fan, ItemKind.Fan, ItemKind.Blender, ItemKind.Microwave, ItemKind.Radio, ItemKind.Washer, ItemKind.FridgeSmall, ItemKind.FridgeLarge, ItemKind.TelevisionAntenna, ItemKind.TelevisionModern, ItemKind.TelevisionVintage, ItemKind.Vacuum, ItemKind.Vacuum };
        private static readonly string[] MiniCharacterNames =
        {
            "character-female-a", "character-female-b", "character-female-c", "character-female-d", "character-female-e", "character-female-f",
            "character-male-a", "character-male-b", "character-male-c", "character-male-d", "character-male-e", "character-male-f"
        };
        private static readonly string[] MiniWorkerNames = { "character-female-b", "character-female-e", "character-male-b", "character-male-e" };

        private static readonly Color Cream = new Color(0.95f, 0.91f, 0.79f);
        private static readonly Color Road = new Color(0.27f, 0.36f, 0.41f);
        private static readonly Color Coral = new Color(0.93f, 0.44f, 0.33f);
        private static readonly Color Teal = new Color(0.22f, 0.69f, 0.67f);
        private static readonly Color Navy = new Color(0.10f, 0.18f, 0.25f);
        private static Material prototypeMaterial;
        private static readonly Dictionary<Material, Material> importedMaterialCache = new Dictionary<Material, Material>();
        private static Sprite roundedUiSprite;
        private static int lastCustomerCharacterIndex = -1;
        private static readonly Dictionary<Color32, Material> materialCache = new Dictionary<Color32, Material>();

        private GameSave save;
        private ShopRuntime[] shops;
        private readonly List<CustomerAgent> customers = new List<CustomerAgent>();
        private readonly Dictionary<string, Text> labels = new Dictionary<string, Text>();
        private readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        private readonly TextMesh[] shopSigns = new TextMesh[4];
        private readonly TextMesh[] resaleSigns = new TextMesh[2];
        private readonly GameObject[] resaleBuildings = new GameObject[2];
        private readonly GameObject[] resaleLots = new GameObject[2];
        private readonly GameObject[,] resaleDetails = new GameObject[2, 3];
        // A clerk behind the till and up to three shoppers, so an open store visibly trades.
        private readonly ResaleShopper[,] resaleShoppers = new ResaleShopper[2, 3];
        private readonly Animator[] resaleClerks = new Animator[2];
        private readonly float[] resaleClerkBusy = new float[2];
        private readonly GameObject[] renovationMarkers = new GameObject[BuildingInvestment.PartCount];
        private readonly Vector3[] renovationMarkerPoints = new Vector3[BuildingInvestment.PartCount];
        private static readonly string[] TurkishShopSigns = { "Ev Aletleri", "Telefon", "Bilgisayar", "Bisiklet" };
        private static readonly string[] EnglishShopSigns = { "Appliances", "Phones", "Computers", "Bicycles" };
        private Canvas canvas;
        private RectTransform safeRoot;
        private Rect lastSafeArea;
        private Text coinText;
        private Text diamondText;
        private Text workerCountText;
        private GameObject splashOverlay;
        private Text playerText;
        private InputField cityInput;
        private InputField nicknameInput;
        private Text noticeText;
        private GameObject noticeToast;
        private Text objectiveText;
        private GameObject objectiveCard;
        private RectTransform objectiveProgressFill;
        private Image cityProgressImage;
        private readonly Image[] renovationProgressImages = new Image[BuildingInvestment.PartCount];
        private readonly Image[] renovationBadgeImages = new Image[BuildingInvestment.PartCount];
        private readonly Image[] dailyGoalProgressImages = new Image[DailyMissions.Count];
        private GameObject settingsPanel;
        private GameObject profilePanel;
        private GameObject goalsPanel;
        private GameObject upgradesPanel;
        private GameObject workerPanel;
        private GameObject rewardsPanel;
        private GameObject cityPanel;
        private GameObject investmentPanel;
        private GameObject mobileStatusPill;
        private GameObject constructionCrew;
        private GameObject cityCelebrationPanel;
        private RectTransform cityCelebrationCard;
        private AudioSource soundSource;
        private AudioClip purchaseSound;
        private AudioClip rewardSound;
        private Camera gameCamera;
        private CameraController cameraController;
        private float targetCameraX { get { return cameraController.TargetX; } set { cameraController.TargetX = value; } }
        private Font font;
        private Font headlineFont;
        private Font buttonFont;
        private Font symbolFont;
        private float noticeUntil;
        private int completedJobs;
        private bool queueSoakMode;
        private float queueSoakElapsed, queueSoakLongestGap, queueSoakLastRepair;
        private const float MinimumRepairHitPixels = 88f;
        private int activeRepairStreak;
        private float lastActiveRepairAt;
        private int repairEffectFrames;
        private int successEffectFrames;
        private readonly int[] completedByKind = new int[Enum.GetValues(typeof(ItemKind)).Length];
        private long completedJobIncome;
        private int selectedShop;
        private int selectedResaleStore = -1;
        private int selectedWorker;
        private RenovationPart selectedRenovationPart;
        private long offlineEarned;
        private float timeScaleBeforeSettings = 1f;
        private float activeSecondRemainder;
        private float nextDailyCheck;
        private float nextConstructionCheck;
        private bool smokeMode;
        private bool smokeChecked;
        private bool economyMode;
        private bool phoneSmokeMode;
        private bool computerSmokeMode;
        private bool saveWriteMode;
        private bool saveReadMode;
        private bool renderMode;
        private bool renderComputerMode;
        private bool renderSafeAreaMode;
        private bool renderSettingsMode;
        private bool renderProfileMode;
        private bool renderGoalsMode;
        private bool renderUpgradesMode;
        private bool renderEndgameMode;
        private bool renderPortraitMode;
        private bool renderCityMode;
        private bool renderResaleMode;
        private bool missionTestMode;
        private bool progressionTestMode;
        private bool settingsTestMode;
        private bool dailyTestMode;
        private bool offlineTestMode;
        private float smokeStartedAt;
        private float nextMobileDiagnostic;
        private float resaleClock;
        private bool saveDirty;
        private float nextAutoSave;
        private bool uiRefreshPending;
        private float nextUiRefresh;
        private readonly Stack<CustomerBody> customerBodyPool = new Stack<CustomerBody>();
        private readonly Dictionary<ItemKind, Stack<PooledItem>> itemPool = new Dictionary<ItemKind, Stack<PooledItem>>();
        private readonly Dictionary<CustomerAgent, CustomerBody> customerBodies = new Dictionary<CustomerAgent, CustomerBody>();
        private Transform poolRoot;
        private static ShopTuning[] offlineTuning;
        private RewardPopups rewardPopups;
        private bool cityTestMode;
        private bool renderCelebrationMode;
        private bool renderRenovationMode;
        private bool renderRenovationCompleteMode;
        private bool investmentTestMode;
        private bool monetizationTestMode;
        private bool routeTestMode;
        private bool UsePortraitLayout { get { return renderPortraitMode || Application.isMobilePlatform || Screen.height > Screen.width * 1.1f; } }

        private sealed class ShopRuntime
        {
            public int index;
            public string titleKey;
            public Vector3 center;
            public Color color;
            public float arrivalInterval;
            public float baseRepairSeconds;
            public int reward;
            public int queueLimit;
            public int unlockCost;
            public int[] stationCosts;
            public int[] speedCosts;
            public int[] queueCosts;
            public int baseQueueLimit;
            public ShopSave state;
            public GameObject building;
            public GameObject lockedCover;
            public readonly Queue<CustomerAgent> queue = new Queue<CustomerAgent>();
            public readonly List<StationController> stations = new List<StationController>();
            public readonly List<Vector3> queuePoints = new List<Vector3>();
            public float arrivalClock;
            public int lostCustomers;
            public float lastQueueNotice;
            public GameObject waitingShelter;
            public GameObject[] helperWorkers;
            public GameObject[] masteryDetails;
            public GameObject[] futureStationMarkers;
            public HelperAgent[] helpers;
            public Renderer emblem;
            public GameObject[] decor;
            public Renderer decorLogo;
        }

        private void Awake()
        {
            BeginBootDiagnostics();
            InitSafety();
            CacheTicks();
            if (Debug.isDebugBuild && Application.isMobilePlatform) gameObject.AddComponent<DebugFpsOverlay>();
            economyMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--economy-test") >= 0;
            queueSoakMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--queue-soak-test") >= 0;
            phoneSmokeMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--phone-smoke-test") >= 0;
            computerSmokeMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--computer-smoke-test") >= 0;
            saveWriteMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--save-write-test") >= 0;
            saveReadMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--save-read-test") >= 0;
            renderComputerMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-computer-test") >= 0;
            renderSafeAreaMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-safe-area-test") >= 0;
            audioTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--audio-test") >= 0;
            renderSettingsMode = audioTestMode || Array.IndexOf(Environment.GetCommandLineArgs(), "--render-settings-test") >= 0;
            renderProfileMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-profile-test") >= 0;
            renderGoalsMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-goals-test") >= 0;
            renderUpgradesMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-upgrades-test") >= 0;
            renderEndgameMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-endgame-test") >= 0;
            renderPortraitMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-portrait-test") >= 0;
            renderCityMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-city-test") >= 0;
            renderResaleMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-resale-test") >= 0;
            renderCelebrationMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-celebration-test") >= 0;
            renderRenovationMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-renovation-test") >= 0;
            renderRenovationCompleteMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-renovation-complete-test") >= 0;
            tutorialTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--tutorial-test") >= 0;
            shiftTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--shift-test") >= 0;
            eventTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--event-test") >= 0;
            tempoTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--tempo-test") >= 0;
            visitorTimelineTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--visitor-timeline-test") >= 0;
            helmetTestMode = !Application.isMobilePlatform && Array.IndexOf(Environment.GetCommandLineArgs(), "--helmet-test") >= 0;
            themeTestMode = !Application.isMobilePlatform && Array.IndexOf(Environment.GetCommandLineArgs(), "--theme-test") >= 0;
            wheelTestMode = !Application.isMobilePlatform && Array.IndexOf(Environment.GetCommandLineArgs(), "--wheel-test") >= 0;
            conveyorTestMode = !Application.isMobilePlatform &&
                (Array.IndexOf(Environment.GetCommandLineArgs(), "--conveyor-test") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "--minigame-test") >= 0);
            menuTestMode = !Application.isMobilePlatform && Array.IndexOf(Environment.GetCommandLineArgs(), "--menu-test") >= 0;
            phoneFeedbackTestMode = !Application.isMobilePlatform && ArgAfter("--open") == "phone-feedback-test";
            storeShowcaseMode = !Application.isMobilePlatform && Array.IndexOf(Environment.GetCommandLineArgs(), "--store-showcase") >= 0;
            funnelTestMode = !Application.isMobilePlatform && Array.IndexOf(Environment.GetCommandLineArgs(), "--funnel-test") >= 0;
            if (tutorialTestMode || shiftTestMode || eventTestMode || tempoTestMode || visitorTimelineTestMode || helmetTestMode || themeTestMode || wheelTestMode || conveyorTestMode || menuTestMode || storeShowcaseMode || funnelTestMode) renderPortraitMode = true;
            renderMode = ScreenshotFlags() || renderComputerMode || renderSafeAreaMode || renderSettingsMode || renderProfileMode || renderGoalsMode || renderUpgradesMode || renderEndgameMode || renderPortraitMode || renderResaleMode || renderCelebrationMode || renderRenovationMode || renderRenovationCompleteMode || Array.IndexOf(Environment.GetCommandLineArgs(), "--render-test") >= 0;
            missionTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--mission-test") >= 0;
            progressionTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--progression-test") >= 0;
            settingsTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--settings-test") >= 0;
            dailyTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--daily-test") >= 0;
            if (dailyTestMode) renderPortraitMode = true; // Exercise the mobile Goals button in the Windows test player.
            offlineTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--offline-test") >= 0;
            cityTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--city-test") >= 0;
            investmentTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--investment-test") >= 0;
            monetizationTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--monetization-test") >= 0;
            routeTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--route-test") >= 0;
            smokeMode = economyMode || phoneSmokeMode || computerSmokeMode || saveWriteMode || saveReadMode || missionTestMode || progressionTestMode || settingsTestMode || dailyTestMode || offlineTestMode || cityTestMode || investmentTestMode || monetizationTestMode || routeTestMode || Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-test") >= 0;
            smokeMode |= queueSoakMode;
            if (smokeMode)
            {
                Time.timeScale = queueSoakMode ? 12f : 5f;
                smokeStartedAt = Time.realtimeSinceStartup;
                string seedArg = Array.Find(Environment.GetCommandLineArgs(), arg => arg.StartsWith("--smoke-seed=", StringComparison.Ordinal));
                int seed = seedArg != null && int.TryParse(seedArg.Substring("--smoke-seed=".Length), out int parsed) ? parsed : 12345;
                UnityEngine.Random.InitState(seed);
            }
            symbolFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font = Resources.Load<Font>("Fonts/RepairTownUI-Regular") ?? symbolFont;
            buttonFont = Resources.Load<Font>("Fonts/RepairTownUI-Bold") ?? font;
            headlineFont = Resources.Load<Font>("Fonts/RepairTownUI-ExtraBold") ?? buttonFont;
            soundSource = gameObject.AddComponent<AudioSource>();
            soundSource.playOnAwake = false;
            purchaseSound = Resources.Load<AudioClip>("Audio/maximize_006") ?? CreateTone("purchase", 540f, 740f, 0.15f);
            rewardSound = Resources.Load<AudioClip>("Audio/confirmation_002") ?? CreateTone("reward", 620f, 940f, 0.18f);
            Load();
            MigrateSoundSwitches();
            BuildSoundscape();
            if (renderMode && (ArgAfter("--language") == "tr" || ArgAfter("--language") == "en"))
                save.language = ArgAfter("--language");
            if (renderMode && Array.IndexOf(Environment.GetCommandLineArgs(), "--render-campaigns") >= 0)
            {
                save.companyName = "Cetinturk";
                save.logoColor = 4;
                save.logoIcon = 4;
                for (int i = 0; i < save.campaignUntilUtcTicks.Length; i++)
                    save.campaignUntilUtcTicks[i] = DateTime.UtcNow.AddHours(1).Ticks;
            }
            // Test players only: --city N shows city N's scenery and prices without playing there.
            string[] commandLine = Environment.GetCommandLineArgs();
            int cityArgument = Array.IndexOf(commandLine, "--city");
            if (!Application.isMobilePlatform && cityArgument >= 0 && cityArgument + 1 < commandLine.Length && int.TryParse(commandLine[cityArgument + 1], out int forcedCity))
                save.cityIndex = Mathf.Max(0, forcedCity);
            if (smokeMode || renderMode) DailyMissions.EnsureCurrent(save, DateTime.UtcNow);
            if (renderEndgameMode)
            {
                save.language = "tr";
                save.phones.unlocked = true;
                save.computers.unlocked = true;
                save.appliances.stations = save.phones.stations = save.computers.stations = 3;
                save.appliances.masteryLevel = 4;
                save.phones.masteryLevel = 2;
                save.computers.masteryLevel = 1;
                save.mission = MissionRewards.Length;
                save.contractTier = 2;
                save.contractStartJobs = 20;
                save.applianceJobs = 17;
                save.phoneJobs = 12;
                save.computerJobs = 9;
                save.coins = 2800;
            }
            if (phoneSmokeMode) save.phones.unlocked = true;
            // --queue-soak-test --all-shops: four busy shops share the 30-customer cap (the case that once stalled).
            if (queueSoakMode && Array.IndexOf(Environment.GetCommandLineArgs(), "--all-shops") >= 0)
            {
                foreach (ShopSave shopSave in new[] { save.appliances, save.phones, save.computers, save.bicycles })
                {
                    shopSave.unlocked = true;
                    shopSave.stations = shopSave.workers = 3;
                }
            }
            if (computerSmokeMode) { save.phones.unlocked = true; save.computers.unlocked = true; }
            if (renderComputerMode) { save.phones.unlocked = true; save.computers.unlocked = true; }
            if (renderResaleMode) { save.city.electronics.unlocked = true; save.city.electronics.shelves = 3; save.city.electronics.storage = 2; save.city.electronics.sales = 1; }
            if (renderProfileMode) { save.language = "tr"; save.nickname = "Usta Tarık"; save.cityName = "Tamirci Mahallesi"; save.applianceJobs = 48; save.phoneJobs = 19; save.totalEarned = 18350; save.playSeconds = 9870; }
            if (renderGoalsMode) { save.language = "tr"; save.applianceJobs = 6; save.totalEarned = 320; }
            if (renderRenovationMode) { save.coins = 820; for (int i = 0; i < BuildingInvestment.PartCount; i++) save.applianceRenovation.invested[i] = BuildingInvestment.Costs[i] / 2; }
            if (renderCelebrationMode || renderRenovationCompleteMode)
            {
                save.applianceRenovation.level = BuildingInvestment.MaxLevel;
                BuildingInvestment.Normalize(save.applianceRenovation);
                save.coins = 1500;
            }
            if (renderCelebrationMode)
            {
                foreach (ShopSave shop in new[] { save.appliances, save.phones, save.computers, save.bicycles })
                {
                    shop.unlocked = true; shop.stations = 3; shop.speedLevel = 3; shop.queueLevel = 2;
                    for (int i = 0; i < 3; i++) shop.workerSkills[i] = 5;
                }
                foreach (ResaleStoreSave store in new[] { save.city.electronics, save.city.furnishings })
                { store.unlocked = true; store.shelves = 3; store.storage = 3; store.sales = 3; }
                save.mission = MissionRewards.Length;
                save.city.finalContractClaimed = true;
            }
            System.Diagnostics.Stopwatch buildClock = System.Diagnostics.Stopwatch.StartNew();
            UstaRules.Normalize(save);
            CustomizeRules.Normalize(save);
            plotLayout = (int[])save.plotOf.Clone();
            BootMark("core:world");
            BuildWorld();
            Debug.Log("[Açılış] Şehir " + buildClock.ElapsedMilliseconds + " ms'de kuruldu");
            // Screenshot automation can frame the outer city without changing a player's saved camera.
            if (renderMode && !Application.isMobilePlatform)
            {
                int viewX = Array.IndexOf(commandLine, "--view-x");
                int viewZ = Array.IndexOf(commandLine, "--view-z");
                if (viewX >= 0 && viewX + 1 < commandLine.Length && float.TryParse(commandLine[viewX + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x))
                    cameraController.TargetX = Mathf.Clamp(x, -26f, cameraController.MaxX);
                if (viewZ >= 0 && viewZ + 1 < commandLine.Length && float.TryParse(commandLine[viewZ + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z))
                    cameraController.TargetZ = Mathf.Clamp(z, CameraController.MinTargetZ, CameraController.MaxTargetZ);
                if (Array.IndexOf(commandLine, "--zoom-in") >= 0)
                    cameraController.ZoomToShop(new Vector3(cameraController.TargetX, 0f, cameraController.TargetZ - CameraController.ShopFocusOffset));
                cameraController.Snap();
            }
            if (!smokeMode && !renderMode)
            {
                SeedOpeningQueue();
                if (save.playSeconds < 60 && save.applianceJobs == 0)
                {
                    cameraController.ZoomToShop(shops[0].center);
                    cameraController.Snap();
                }
                else if (cityTier > 0)
                {
                    cameraController.FocusOn(new Vector3(1.5f, 0f, -9.5f));
                    cameraController.Snap();
                }
            }
            if (renderComputerMode) { selectedShop = 2; cameraController.ZoomToShop(ShopCenter(2)); cameraController.Snap(); }
            if (renderEndgameMode) { selectedShop = 1; cameraController.ZoomToShop(ShopCenter(1)); cameraController.Snap(); }
            if (renderResaleMode) { selectedResaleStore = 0; cameraController.ZoomToShop(ResaleCenter(0)); cameraController.Snap(); }
            if (renderMode) FocusForScreenshot();
            BootMark("core:interface");
            BuildInterface();
            BuildEffects();
            PolishModals();
            BuildZoomOutButton();
            BootStep("photo", BuildPhotoMode);
            BootStep("rate", BuildRatePanel);
            BootStep("shop", BuildShopPanel);
            BootStep("friends", BuildFriendsPanel);
            BootStep("construction", BuildConstructionUi);
            ReplaceRowIcon("settingsDay", SunIcon());
            ReplaceRowIcon("settingsPhoto", CameraIcon());
            BootStep("menuIcon", AddMenuIcon);
            Haptics.Enabled = !save.hapticsOff;
            BootStep("guide", BuildGuide);
            BuildQueuePatience();
            BuildShiftUi();
            BootStep("language", BuildLanguageToggle);
            BootStep("tills", BuildTills);
            BootStep("hourglass", BuildHourglass);
            BootStep("resale", BuildResalePanel);
            BootStep("manager", AddManagerRow);
            BootStep("arcade", BuildArcade);
            BootStep("loginCalendar", BuildLoginCalendar);
            BootStep("dial", BuildQuickFixDial);
            BootStep("chestBadge", BuildShopTabBadge);
            BootStep("restyle", RestyleV20);
            BootStep("customize", BuildCustomize);
            BootStep("usta", BuildUsta);
            BootStep("upgradePager", BuildUpgradePager);
            BootStep("packs", ClaimPendingPacks);
            BootMark("core:start");
            rewardPopups = new RewardPopups(canvas.GetComponent<RectTransform>(), gameCamera, headlineFont, () => ShiftReportOpen);
            RefreshAll();
            if (!smokeMode && !renderMode)
            {
                BeginFirstSessionFunnel();
                RecordReturnDay();
                StartCoroutine(ShowBrandSplash());
            }
            if (!smokeMode && !renderMode) StartMonetization(false);
            if (!smokeMode && !renderMode && string.IsNullOrEmpty(save.companyName)) OpenCompanyPanel();
            if (!smokeMode && !renderMode && MonetizationRules.OfflineDoubleOffered(offlineEarned)) ShowWelcomeBack();
            if (!smokeMode && !renderMode && SaveSystem.LastQuarantinePath != null)
                Notice(save.language == "tr" ? "Kayıt dosyası okunamadı; yeni oyun başladı. Eski dosyanın kopyası saklandı."
                    : "Your save could not be read, so a new game started. A copy of the old file was kept.");
            else if (offlineEarned > 0) Notice(T("offlineEarned") + " +" + offlineEarned + " " + T("coins"));
            if (!smokeMode && !renderMode && CityRules.FeaturedShop(save.cityIndex) >= 0) StartCoroutine(ShowDistrictSpecialty());
            if (!smokeMode && !renderMode && loginPanel != null) StartCoroutine(ShowLoginWhenFree());
            if (renderSettingsMode) ToggleSettings();
            if (renderProfileMode) { ToggleSettings(); ToggleProfile(); }
            if (renderGoalsMode) ToggleGoalsPanel();
            if (renderUpgradesMode) ToggleUpgrades();
            if (renderCityMode) ToggleCityPanel();
            if (renderRenovationMode || renderRenovationCompleteMode) OpenInvestmentPanel();
            if (renderMode) OpenForScreenshot();
            FinishBoot();
        }

        private void Start()
        {
            if (renderMode && ArgAfter("--open") == "companyLogo" && !CheckCompanyLogo()) { Application.Quit(1); return; }
            if (helmetTestMode) { StartCoroutine(RunHelmetTest()); return; }
            if (themeTestMode) { StartCoroutine(RunThemeTest()); return; }
            if (wheelTestMode) { StartCoroutine(RunWheelTest()); return; }
            if (conveyorTestMode) { StartCoroutine(RunConveyorTest()); return; }
            if (menuTestMode) { StartCoroutine(RunMenuTest()); return; }
            if (phoneFeedbackTestMode)
            {
                StartCoroutine(RunPhoneFeedbackTest());
                return;
            }
            if (storeShowcaseMode) { StartCoroutine(RunStoreShowcase()); return; }
            if (funnelTestMode) { StartCoroutine(RunFunnelTest()); return; }
            if (tutorialTestMode) { StartCoroutine(RunTutorialTest()); return; }
            if (shiftTestMode) { StartCoroutine(RunShiftTest()); return; }
            if (eventTestMode) { StartCoroutine(RunCourierTest()); return; }
            if (tempoTestMode) { StartCoroutine(RunTempoTest()); return; }
            if (visitorTimelineTestMode) { StartCoroutine(RunCityEventTimeline()); return; }
            if (audioTestMode && !CheckSoundscape()) { Application.Quit(1); return; }
            if (renderMode)
            {
                if ((renderPortraitMode || renderProfileMode || renderGoalsMode) && Screen.height <= Screen.width)
                {
                    Debug.LogError("FAIL portrait render test: launch with -screen-width 900 -screen-height 1600 -screen-fullscreen 0");
                    Application.Quit(1);
                    return;
                }
                if (renderSafeAreaMode && !ValidateSafeAreaLayout()) { Application.Quit(1); return; }
                StartCoroutine(RenderTest());
                return;
            }
            if (saveWriteMode || saveReadMode) { RunSaveTest(); return; }
            if (missionTestMode) { RunMissionTest(); return; }
            if (progressionTestMode) { RunProgressionTest(); return; }
            if (settingsTestMode) { RunSettingsTest(); return; }
            if (dailyTestMode) { RunDailyTest(); return; }
            if (offlineTestMode) { RunOfflineTest(); return; }
            if (cityTestMode) { RunCityTest(); return; }
            if (investmentTestMode) { RunInvestmentTest(); return; }
            if (monetizationTestMode) { RunMonetizationTest(); return; }
            if (routeTestMode) { RunRouteTest(); return; }
            if (!economyMode) return;
            bool initialButtonPassed = buttons["station"].interactable && !buttons["phone"].interactable;
            bool upgradePanelPassed = !upgradesPanel.activeSelf;
            buttons["upgrades"].onClick.Invoke();
            upgradePanelPassed &= upgradesPanel.activeSelf;
            buttons["upgradesClose"].onClick.Invoke();
            upgradePanelPassed &= !upgradesPanel.activeSelf;
            long coinsBeforeStation = save.coins;
            buttons["station"].onClick.Invoke();
            bool stationPassed = save.appliances.stations == 2 && save.coins == coinsBeforeStation - shops[0].stationCosts[0] && !buttons["station"].interactable;
            save.coins = 100;
            RefreshAll();
            buttons["speed"].onClick.Invoke();
            bool speedPassed = save.appliances.speedLevel == 1 && save.coins == 50;
            save.coins = shops[0].queueCosts[0];
            RefreshAll();
            buttons["queue"].onClick.Invoke();
            bool queuePassed = save.appliances.queueLevel == 1 && shops[0].queueLimit == 7 && save.coins == 0;
            save.coins = shops[1].unlockCost;
            RefreshAll();
            bool unlockButtonPassed = buttons["phone"].interactable;
            buttons["phone"].onClick.Invoke();
            bool unlockPassed = save.phones.unlocked && save.coins == 0 && selectedShop == 1;
            save.phones.stations = 2;
            save.coins = shops[2].unlockCost;
            RefreshAll();
            bool computerButtonPassed = buttons["phone"].interactable;
            buttons["phone"].onClick.Invoke();
            bool computerPassed = save.computers.unlocked && save.coins == 0 && selectedShop == 2;
            bool cameraPassed = CameraFocusedOn(shops[2].center);
            buttons["applianceTab"].onClick.Invoke();
            cameraPassed &= selectedShop == 0 && CameraFocusedOn(shops[0].center);
            buttons["computerTab"].onClick.Invoke();
            cameraPassed &= selectedShop == 2 && CameraFocusedOn(shops[2].center);
            save.computers.stations = 2;
            save.coins = shops[3].unlockCost;
            RefreshAll();
            bool bicycleButtonPassed = buttons["phone"].interactable;
            buttons["phone"].onClick.Invoke();
            bool bicyclePassed = save.bicycles.unlocked && save.coins == 0 && selectedShop == 3;
            cameraPassed &= CameraFocusedOn(shops[3].center);
            // A drag must keep the ground point under the finger: it moves exactly as far as the finger.
            cameraController.Snap();
            Vector2 middle = new Vector2(gameCamera.pixelWidth * 0.5f, gameCamera.pixelHeight * 0.5f);
            Ray middleRay = gameCamera.ScreenPointToRay(middle);
            new Plane(Vector3.up, Vector3.zero).Raycast(middleRay, out float middleDistance);
            Vector3 anchor = middleRay.GetPoint(middleDistance);
            cameraController.Pan(60f);
            cameraController.Snap();
            Vector3 anchorOnScreen = gameCamera.WorldToScreenPoint(anchor);
            cameraPassed &= Mathf.Abs(anchorOnScreen.x - middle.x - 60f) < 2f && Mathf.Abs(anchorOnScreen.y - middle.y) < 2f;
            cameraController.FocusOn(shops[3].center);
            cameraController.Pan(100f);
            cameraPassed &= targetCameraX < shops[3].center.x;
            cameraController.Pan(-100000f);
            cameraPassed &= Mathf.Approximately(targetCameraX, cameraController.MaxX);
            cameraController.FocusOn(shops[3].center);
            string before = save.language;
            buttons["language"].onClick.Invoke();
            bool languagePassed = save.language != before;
            bool passed = initialButtonPassed && upgradePanelPassed && stationPassed && speedPassed && queuePassed && unlockButtonPassed && unlockPassed && computerButtonPassed && computerPassed && bicycleButtonPassed && bicyclePassed && cameraPassed && languagePassed;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity economy smoke: ui=" + initialButtonPassed + ", upgradePanel=" + upgradePanelPassed + ", station=" + stationPassed + ", speed=" + speedPassed + ", queue=" + queuePassed + ", phoneUi=" + unlockButtonPassed + ", phone=" + unlockPassed + ", computerUi=" + computerButtonPassed + ", computer=" + computerPassed + ", bicycleUi=" + bicycleButtonPassed + ", bicycle=" + bicyclePassed + ", camera=" + cameraPassed + ", language=" + languagePassed);
            Application.Quit(passed ? 0 : 1);
        }

        private void RunSaveTest()
        {
            try
            {
                string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../TestData/repair-town-save-test.json"));
                if (saveWriteMode)
                {
                    save.coins = 123;
                    save.appliances.stations = 2;
                    save.appliances.speedLevel = 1;
                    save.appliances.queueLevel = 2;
                    save.phones.unlocked = true;
                    save.computers.unlocked = true;
                    save.bicycles.unlocked = true;
                    save.bicycles.stations = 2;
                    save.bicycleJobs = 4;
                    save.cityName = "Tamir Vadisi";
                    save.nickname = "Usta 42";
                    save.totalEarned = 1200;
                    save.playSeconds = 3660;
                    save.dailyMissions.utcDayTicks = new DateTime(2026, 10, 9, 0, 0, 0, DateTimeKind.Utc).Ticks;
                    save.dailyMissions.repairsAtStart = 8;
                    save.dailyMissions.earningsAtStart = 900;
                    save.dailyMissions.claimedMask = 3;
                    save.lastDailyDiamondUtcTicks = new DateTime(2026, 10, 9, 10, 0, 0, DateTimeKind.Utc).Ticks;
                    save.mission = 4;
                    save.applianceJobs = 9;
                    save.phoneJobs = 5;
                    save.language = "tr";
                    save.soundEnabled = false;
                    save.lastSavedUtcTicks = new DateTime(2026, 10, 9, 12, 0, 0, DateTimeKind.Utc).Ticks;
                    WriteSaveFile(path, save);
                    save.coins = 456;
                    WriteSaveFile(path, save);
                    Debug.Log("PASS Unity save write test: two generations written");
                }
                else
                {
                    GameSave current = ReadValidSave(path);
                    bool currentPassed = current != null && current.version == 13 && current.city != null && current.applianceRenovation != null && current.coins == 456 && current.appliances.stations == 2 && current.appliances.speedLevel == 1 && current.appliances.queueLevel == 2 && current.phones.unlocked && current.computers.unlocked && current.bicycles.unlocked && current.bicycles.stations == 2 && current.bicycleJobs == 4 && current.cityName == "Tamir Vadisi" && current.nickname == "Usta 42" && current.totalEarned == 1200 && current.playSeconds == 3660 && current.dailyMissions != null && current.dailyMissions.claimedMask == 3 && current.dailyMissions.repairsAtStart == 8 && current.lastDailyDiamondUtcTicks > 0 && current.mission == 4 && current.applianceJobs == 9 && current.phoneJobs == 5 && current.language == "tr" && !current.soundEnabled && current.lastSavedUtcTicks > 0;
                    File.WriteAllText(path, "{broken-json");
                    GameSave backup = ReadValidSave(path);
                    bool backupPassed = backup != null && backup.coins == 123;
                    string legacyPath = path + ".legacy";
                    File.WriteAllText(legacyPath, "{\"version\":1,\"coins\":321,\"language\":\"en\",\"appliances\":{\"unlocked\":true,\"stations\":2,\"speedLevel\":1},\"phones\":{\"unlocked\":true,\"stations\":1,\"speedLevel\":0}}");
                    GameSave legacy = ReadValidSave(legacyPath);
                    bool migrationPassed = legacy != null && legacy.version == 13 && legacy.city != null && legacy.applianceRenovation != null && legacy.coins == 321 && legacy.totalEarned == 0 && legacy.playSeconds == 0 && legacy.appliances.stations == 2 && legacy.appliances.workers == 2 && legacy.phones.unlocked && legacy.computers != null && !legacy.computers.unlocked && legacy.mission == 0 && legacy.soundEnabled && legacy.appliances.queueLevel == 0 && legacy.lastSavedUtcTicks == 0;
                    string v5Path = path + ".v5";
                    File.WriteAllText(v5Path, "{\"version\":5,\"coins\":999,\"mission\":7,\"applianceJobs\":20,\"phoneJobs\":10,\"computerJobs\":5,\"appliances\":{\"unlocked\":true,\"stations\":3},\"phones\":{\"unlocked\":true,\"stations\":3},\"computers\":{\"unlocked\":true,\"stations\":3}}");
                    GameSave v5 = ReadValidSave(v5Path);
                    bool v5MigrationPassed = v5 != null && v5.version == 13 && v5.contractStartJobs == 35 && v5.contractTier == 0 && v5.appliances.workers == 3;
                    string v7Path = path + ".v7";
                    File.WriteAllText(v7Path, "{\"version\":7,\"coins\":200,\"diamonds\":7,\"appliances\":{\"unlocked\":true,\"stations\":2,\"workerSkills\":[2,1,0]},\"phones\":{\"unlocked\":true},\"computers\":{\"unlocked\":true}}");
                    GameSave v7 = ReadValidSave(v7Path);
                    bool v7MigrationPassed = v7 != null && v7.version == 13 && v7.diamonds == 7 && v7.appliances.workerSkills[0] == 2 && v7.bicycles != null && !v7.bicycles.unlocked && v7.city != null;
                    string v10Path = path + ".v10";
                    File.WriteAllText(v10Path, "{\"version\":10,\"coins\":200,\"appliances\":{\"unlocked\":true},\"phones\":{\"unlocked\":false}}");
                    GameSave v10 = ReadValidSave(v10Path);
                    bool v10MigrationPassed = v10 != null && v10.version == 13 && v10.coins == 200 && v10.totalEarned == 0 && v10.playSeconds == 0 && v10.dailyMissions != null && v10.dailyMissions.claimedMask == 0;
                    bool passed = currentPassed && backupPassed && migrationPassed && v5MigrationPassed && v7MigrationPassed && v10MigrationPassed;
                    Debug.Log((passed ? "PASS" : "FAIL") + " Unity save read test: roundtrip=" + currentPassed + ", backup=" + backupPassed + ", v1Migration=" + migrationPassed + ", v5Migration=" + v5MigrationPassed + ", v7Migration=" + v7MigrationPassed + ", v10Migration=" + v10MigrationPassed);
                    Application.Quit(passed ? 0 : 1);
                    return;
                }
                Application.Quit(0);
            }
            catch (Exception error)
            {
                Debug.LogError("FAIL Unity save test: " + error);
                Application.Quit(1);
            }
        }

        private void RunCityTest()
        {
            try
            {
                GameSave sample = new GameSave();
                ShopSave[] workshops = { sample.appliances, sample.phones, sample.computers, sample.bicycles };
                foreach (ShopSave workshop in workshops)
                {
                    workshop.unlocked = true;
                    workshop.stations = 3;
                    workshop.speedLevel = 3;
                    workshop.queueLevel = 2;
                    for (int i = 0; i < 3; i++) workshop.workerSkills[i] = 5;
                }
                ResaleStoreSave[] stores = { sample.city.electronics, sample.city.furnishings };
                foreach (ResaleStoreSave store in stores) { store.unlocked = true; store.shelves = 3; store.storage = 3; store.sales = 3; }
                sample.mission = MissionRewards.Length;
                sample.applianceJobs = 120;
                sample.city.finalContractClaimed = true;
                sample.applianceRenovation.level = 2;
                BuildingInvestment.Normalize(sample.applianceRenovation);
                bool all = CityCompletionService.Evaluate(sample).complete;
                sample.applianceRenovation.level = 1;
                bool missingRenovation = !CityCompletionService.Evaluate(sample).complete;
                sample.applianceRenovation.level = 2;
                sample.bicycles.unlocked = false;
                bool missingWorkshop = !CityCompletionService.Evaluate(sample).complete;
                sample.bicycles.unlocked = true;
                sample.city.furnishings.unlocked = false;
                bool missingStore = !CityCompletionService.Evaluate(sample).complete;
                sample.city.furnishings.unlocked = true;
                sample.phones.speedLevel = 2;
                bool missingUpgrade = !CityCompletionService.Evaluate(sample).complete;
                sample.phones.speedLevel = 3;
                sample.city.finalContractClaimed = false;
                bool missingFinal = !CityCompletionService.Evaluate(sample).complete;
                sample.city.finalContractClaimed = true;
                bool claimed = CityCompletionService.TryClaimCompletion(sample) && sample.city.modernCenterUnlocked && sample.coins == 2580 && sample.diamonds == 25;
                bool singleReward = !CityCompletionService.TryClaimCompletion(sample) && sample.coins == 2580 && sample.diamonds == 25;
                string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../TestData/repair-town-city-test.json"));
                WriteSaveFile(path, sample);
                GameSave loaded = ReadValidSave(path);
                bool persisted = loaded != null && loaded.city.completionRewardClaimed && loaded.city.modernCenterUnlocked && CityCompletionService.Evaluate(loaded).complete;
                loaded.lastDailyDiamondUtcTicks = 0;
                loaded.appliances.masteryLevel = 1000000;
                bool repeatablesExcluded = CityCompletionService.Evaluate(loaded).complete;
                // A released city's frozen completion and unlock survive later optional content.
                loaded.city.requirementVersion = 1;
                loaded.bicycles.unlocked = false;
                bool versionPreserved = loaded.city.completionRewardClaimed && loaded.city.modernCenterUnlocked && CityCompletionService.Evaluate(loaded).percent == 100;
                save.coins = 100000;
                save.computers.unlocked = true;
                save.appliances.stations = 3;
                RefreshAll();
                UpgradeResaleStore(0);
                for (int i = 0; i < 9; i++) UpgradeResaleStore(0);
                bool storeButtons = save.city.electronics.unlocked && save.city.electronics.shelves == 3 && save.city.electronics.storage == 3 && save.city.electronics.sales == 3 && ResaleIncome(save.city.electronics, 8) == 80;
                for (int i = 0; i < 5; i++) buttons["workerCoinSkill"].onClick.Invoke();
                bool coinTraining = save.appliances.workerSkills[0] == 5 && save.diamonds == 5;
                ShopSave[] currentShops = { save.appliances, save.phones, save.computers, save.bicycles };
                foreach (ShopSave workshop in currentShops)
                {
                    workshop.unlocked = true; workshop.stations = 3; workshop.speedLevel = 3; workshop.queueLevel = 2;
                    for (int i = 0; i < 3; i++) workshop.workerSkills[i] = 5;
                }
                foreach (ResaleStoreSave store in new[] { save.city.electronics, save.city.furnishings })
                { store.unlocked = true; store.shelves = 3; store.storage = 3; store.sales = 3; }
                save.mission = MissionRewards.Length;
                save.city.finalContractClaimed = true;
                save.applianceRenovation.level = 2;
                BuildingInvestment.Normalize(save.applianceRenovation);
                RefreshAll();
                bool celebration = cityCelebrationPanel.activeSelf && save.city.completionRewardClaimed && save.city.modernCenterUnlocked;
                buttons["celebrationClose"].onClick.Invoke();
                celebration &= !cityCelebrationPanel.activeSelf && cityPanel.activeSelf;
                bool passed = all && missingRenovation && missingWorkshop && missingStore && missingUpgrade && missingFinal && claimed && singleReward && persisted && repeatablesExcluded && versionPreserved && storeButtons && coinTraining && celebration;
                Debug.Log((passed ? "PASS" : "FAIL") + " Unity city test: all=" + all + ", missingRenovation=" + missingRenovation + ", missingWorkshop=" + missingWorkshop + ", missingStore=" + missingStore + ", missingUpgrade=" + missingUpgrade + ", missingFinal=" + missingFinal + ", rewardOnce=" + singleReward + ", persisted=" + persisted + ", repeatablesExcluded=" + repeatablesExcluded + ", versionPreserved=" + versionPreserved + ", storeButtons=" + storeButtons + ", coinTraining=" + coinTraining + ", celebration=" + celebration);
                Application.Quit(passed ? 0 : 1);
            }
            catch (Exception error) { Debug.LogError("FAIL Unity city test: " + error); Application.Quit(1); }
        }

        private void RunInvestmentTest()
        {
            try
            {
                GameSave sample = new GameSave { coins = 250 };
                bool first = BuildingInvestment.TryContribute(sample, RenovationPart.Floor, 50, out long charged, out bool completed) && charged == 50 && !completed && sample.coins == 200 && BuildingInvestment.VisualStage(sample.applianceRenovation, RenovationPart.Floor) == 2;
                bool capped = BuildingInvestment.TryContribute(sample, RenovationPart.Floor, long.MaxValue, out charged, out completed) && charged == 30 && sample.coins == 170 && !completed;
                bool noDuplicate = !BuildingInvestment.TryContribute(sample, RenovationPart.Floor, 50, out charged, out completed) && charged == 0;
                sample.coins = 10000;
                for (int i = 1; i < BuildingInvestment.PartCount; i++) BuildingInvestment.TryContribute(sample, (RenovationPart)i, long.MaxValue, out charged, out completed);
                bool construction = !completed && sample.applianceRenovation.level == 1 && BuildingInvestment.IsBuilding(sample.applianceRenovation) && BuildingInvestment.TotalInvested(sample.applianceRenovation) == BuildingInvestment.TotalCost;
                int beforeHire = BuildingInvestment.RemainingSeconds(sample.applianceRenovation, DateTime.UtcNow);
                BuildingInvestment.AccelerateForHire(sample.applianceRenovation, 1, 2, DateTime.UtcNow);
                bool faster = BuildingInvestment.RemainingSeconds(sample.applianceRenovation, DateTime.UtcNow) < beforeHire;
                bool level = BuildingInvestment.TryFinish(sample, DateTime.UtcNow.AddMinutes(5)) && sample.applianceRenovation.level == 2 && sample.diamonds == 7;
                bool rewardOnce = !BuildingInvestment.TryFinish(sample, DateTime.UtcNow.AddMinutes(5)) && !BuildingInvestment.TryContribute(sample, RenovationPart.Exterior, long.MaxValue, out charged, out completed) && sample.diamonds == 7;
                bool distinctEffects = Math.Abs(BuildingInvestment.ArrivalFactor(sample.applianceRenovation) - 1.12f) < 0.001f && Math.Abs(BuildingInvestment.RepairFactor(sample.applianceRenovation) - 1.16f) < 0.001f && Math.Abs(BuildingInvestment.RevenueFactor(sample.applianceRenovation) - 1.20f) < 0.001f;
                bool projections = true;
                foreach (int seconds in new[] { 300, 900, 3600, 604800, 2592000 })
                {
                    EconomyProjection baseCase = EconomyBalanceSimulator.ProjectFirstWorkshop(seconds, 1, 9.5f, 12f, 23, new BuildingRenovationSave());
                    EconomyProjection renovated = EconomyBalanceSimulator.ProjectFirstWorkshop(seconds, 1, 9.5f, 12f, 23, sample.applianceRenovation);
                    projections &= baseCase.repairedJobs <= baseCase.arrivingCustomers && renovated.repairedJobs <= renovated.arrivingCustomers && renovated.earnedCoins >= baseCase.earnedCoins && renovated.earnedCoins > 0;
                    Debug.Log("ECONOMY_PROJECTION seconds=" + seconds + " base=" + baseCase.earnedCoins + " renovated=" + renovated.earnedCoins + " jobs=" + baseCase.repairedJobs + "/" + renovated.repairedJobs);
                }
                string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../TestData/repair-town-investment-test.json"));
                WriteSaveFile(path, sample);
                GameSave loaded = ReadValidSave(path);
                bool persisted = loaded != null && loaded.applianceRenovation.level == 2 && loaded.applianceRenovation.invested[5] == BuildingInvestment.Costs[5] && loaded.diamonds == 7;
                GameSave oldSave = new GameSave { version = 9, applianceRenovation = null };
                string legacyPath = path + ".old";
                File.WriteAllText(legacyPath, JsonUtility.ToJson(oldSave));
                GameSave migrated = ReadValidSave(legacyPath);
                bool migration = migrated != null && migrated.version == 13 && migrated.applianceRenovation != null && migrated.applianceRenovation.level == 1;
                save.coins = 250;
                selectedRenovationPart = RenovationPart.Shelves;
                buttons["investSmall"].onClick.Invoke();
                bool ui = save.applianceRenovation.invested[2] == 50 && save.coins == 200 && shops[0].building.GetComponent<RenovationVisualController>() != null;
                save.diamonds = 20;
                buttons["workerHire"].onClick.Invoke();
                bool hire = save.appliances.workers == 2 && save.diamonds == 18 && shops[0].helperWorkers[0].activeSelf;
                for (int worker = 0; worker < 4; worker++) buttons["workerHire"].onClick.Invoke();
                hire &= save.appliances.workers == MaxWorkers && save.diamonds == 6 && !buttons["workerHire"].interactable && shops[0].helperWorkers[1].activeSelf;
                bool worldTap = true;
                if (UsePortraitLayout)
                {
                    investmentPanel.SetActive(false);
                    selectedRenovationPart = RenovationPart.Shelves;
                    RefreshAll();
                    cameraController.ZoomToShop(shops[0].center);
                    cameraController.Snap();
                    Vector3 floorPoint = renovationMarkerPoints[0];
                    Vector3 screenPoint = gameCamera.WorldToScreenPoint(new Vector3(floorPoint.x, 0f, floorPoint.z));
                    OnWorldTap(new Vector2(screenPoint.x, screenPoint.y));
                    worldTap = selectedRenovationPart == RenovationPart.Floor && investmentPanel.activeSelf;
                }
                bool passed = first && capped && noDuplicate && construction && faster && level && rewardOnce && distinctEffects && projections && persisted && migration && ui && hire && worldTap;
                Debug.Log((passed ? "PASS" : "FAIL") + " Unity investment test: partial=" + first + ", capped=" + capped + ", noDuplicate=" + noDuplicate + ", construction=" + construction + ", faster=" + faster + ", level=" + level + ", rewardOnce=" + rewardOnce + ", distinctEffects=" + distinctEffects + ", projections=" + projections + ", persisted=" + persisted + ", migration=" + migration + ", ui=" + ui + ", hire=" + hire + ", worldTap=" + worldTap);
                Application.Quit(passed ? 0 : 1);
            }
            catch (Exception error) { Debug.LogError("FAIL Unity investment test: " + error); Application.Quit(1); }
        }

        private void RunMissionTest()
        {
            save.applianceJobs = 3;
            bool first = CheckMissions() == 30 && save.mission == 1;
            save.appliances.stations = 2;
            bool second = CheckMissions() == 40 && save.mission == 2;
            save.phones.unlocked = true;
            bool third = CheckMissions() == 60 && save.mission == 3;
            save.phoneJobs = 5;
            bool fourth = CheckMissions() == 80 && save.mission == 4;
            save.phones.stations = 2;
            bool fifth = CheckMissions() == 100 && save.mission == 5;
            save.computers.unlocked = true;
            bool sixth = CheckMissions() == 150 && save.mission == 6;
            save.computerJobs = 5;
            bool seventh = CheckMissions() == 200 && save.mission == 7;
            bool noDoublePay = CheckMissions() == 0 && save.coins == 740;
            bool passed = first && second && third && fourth && fifth && sixth && seventh && noDoublePay;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity mission test: stages=" + save.mission + ", coins=" + save.coins + ", noDoublePay=" + noDoublePay);
            Application.Quit(passed ? 0 : 1);
        }

        private void RunProgressionTest()
        {
            save.language = "tr";
            save.coins = 1000;
            save.appliances.stations = 3;
            RefreshAll();
            bool button = buttons["station"].interactable && labels["station"].text.Contains("Ustalık");
            buttons["station"].onClick.Invoke();
            bool mastery = save.appliances.masteryLevel == 1 && save.coins == 820 && RewardForShop(shops[0]) == 18;
            save.mission = MissionRewards.Length;
            save.contractStartJobs = TotalSavedJobs();
            save.applianceJobs = 10;
            long first = EconomyRules.ContractReward(0), second = EconomyRules.ContractReward(1);
            bool contract = CheckMissions() == first && save.contractTier == 1 && save.coins == 820 + first;
            bool noDoublePay = CheckMissions() == 0 && save.coins == 820 + first;
            save.applianceJobs = 25;
            bool nextContract = CheckMissions() == second && save.contractTier == 2 && save.coins == 820 + first + second;
            int diamondsBefore = save.diamonds;
            buttons["dailyDiamond"].onClick.Invoke();
            bool noPassiveDiamond = save.diamonds == diamondsBefore && investmentPanel.activeSelf;
            bool chapter = T("unlockBike") == "Bisiklet servisini aç" && T("chapterSoon") == "Sonraki bölüm yakında";
            bool models = true;
            int modelCount = 0;
            foreach (ItemKind kind in Enum.GetValues(typeof(ItemKind)))
            {
                string model = ModelName(kind);
                if (string.IsNullOrEmpty(model)) continue;
                modelCount++;
                models &= Resources.Load<GameObject>((model.StartsWith("Bicycle", StringComparison.Ordinal) ? "OriginalModels/" : "KenneyFurniture/") + model) != null;
            }
            bool variety = modelCount >= 10 && ItemBonus(ItemKind.TelevisionModern) != ItemBonus(ItemKind.Toaster) && ItemTimeMultiplier(ItemKind.FridgeLarge) > ItemTimeMultiplier(ItemKind.Toaster);
            bool characters = Resources.Load<RuntimeAnimatorController>("MiniCharacters/Worker") != null;
            foreach (string modelName in MiniCharacterNames) characters &= Resources.Load<GameObject>("MiniCharacters/" + modelName) != null;
            bool architecture = Resources.Load<GameObject>("KenneyBuilding/wall-window-wide-square-detailed") != null && Resources.Load<GameObject>("KenneyBuilding/wall-low") != null && Resources.Load<GameObject>("KenneyBuilding/column") != null;
            bool passed = button && mastery && contract && noDoublePay && nextContract && noPassiveDiamond && chapter && models && variety && characters && architecture;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity progression test: button=" + button + ", mastery=" + mastery + ", contract=" + contract + ", noDoublePay=" + noDoublePay + ", nextContract=" + nextContract + ", noPassiveDiamond=" + noPassiveDiamond + ", chapter=" + chapter + ", models=" + models + "(" + modelCount + "), variety=" + variety + ", characters=" + characters + "(" + MiniCharacterNames.Length + "), architecture=" + architecture);
            Application.Quit(passed ? 0 : 1);
        }

        private void RunSettingsTest()
        {
            bool closedInitially = !settingsPanel.activeSelf;
            buttons["settings"].onClick.Invoke();
            bool opened = settingsPanel.activeSelf;
            string previousLanguage = save.language;
            buttons[previousLanguage == "tr" ? "settingsEnglish" : "settingsTurkish"].onClick.Invoke();
            bool language = save.language != previousLanguage;
            buttons["settingsSound"].onClick.Invoke();
            bool sound = save.musicOff;
            cityInput.text = "  Yeni Mahalle  ";
            nicknameInput.text = "  Usta 42  ";
            buttons["settingsProfile"].onClick.Invoke();
            bool profile = profilePanel.activeSelf && labels["profileName"].text == "Usta 42" && labels["profileCity"].text == "Yeni Mahalle";
            buttons["profileClose"].onClick.Invoke();
            profile &= !profilePanel.activeSelf && settingsPanel.activeSelf;
            GameSave metrics = new GameSave { applianceJobs = 20, phoneJobs = 3, playSeconds = 3670 };
            PlayerProfileStats.CreditCoins(metrics, 200);
            bool counters = PlayerProfileStats.TotalRepairs(metrics) == 23 && PlayerProfileStats.TownLevel(metrics) == 2 && metrics.coins == 280 && metrics.totalEarned == 200 && PlayerProfileStats.PlayTime(metrics.playSeconds, true) == "1 sa 1 dk";
            buttons["settingsClose"].onClick.Invoke();
            bool closed = !settingsPanel.activeSelf;
            bool names = save.cityName == "Yeni Mahalle" && save.nickname == "Usta 42" && labels["title"].text == "Yeni Mahalle";
            bool passed = closedInitially && opened && language && sound && names && profile && counters && closed;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity settings and profile test: open=" + opened + ", language=" + language + ", sound=" + sound + ", names=" + names + ", profile=" + profile + ", counters=" + counters + ", close=" + closed);
            Application.Quit(passed ? 0 : 1);
        }

        private void RunDailyTest()
        {
            buttons["mobileGoals"].onClick.Invoke();
            bool opened = goalsPanel.activeSelf;
            save.applianceJobs = 5;
            RefreshAll();
            bool firstReady = buttons["dailyClaim0"].interactable && !buttons["dailyClaim1"].interactable;
            buttons["dailyClaim0"].onClick.Invoke();
            bool first = save.dailyMissions.claimedMask == 1 && save.coins == 120 && !buttons["dailyClaim0"].interactable;
            buttons["dailyClaim0"].onClick.Invoke();
            bool noRepeat = save.coins == 120;
            save.applianceJobs = 15;
            save.totalEarned = 300;
            RefreshAll();
            buttons["dailyClaim1"].onClick.Invoke();
            buttons["dailyClaim2"].onClick.Invoke();
            bool all = save.dailyMissions.claimedMask == 7 && save.diamonds == 6 && save.coins == 320;
            bool nextDay = DailyMissions.EnsureCurrent(save, DateTime.UtcNow.AddDays(1)) && save.dailyMissions.claimedMask == 0 && DailyMissions.Progress(save, 0) == 0 && DailyMissions.Progress(save, 2) == 0;
            buttons["goalsClose"].onClick.Invoke();
            bool closed = !goalsPanel.activeSelf;
            bool passed = opened && firstReady && first && noRepeat && all && nextDay && closed;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity daily goals test: open=" + opened + ", first=" + first + ", once=" + noRepeat + ", all=" + all + ", reset=" + nextDay + ", close=" + closed);
            Application.Quit(passed ? 0 : 1);
        }

        private void RunOfflineTest()
        {
            DateTime now = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc);
            GameSave sample = new GameSave { lastSavedUtcTicks = now.AddHours(-1).Ticks };
            long firstHour = CalculateOfflineReward(sample, now);
            sample.lastSavedUtcTicks = now.AddDays(-1).Ticks;
            long capped = CalculateOfflineReward(sample, now);
            sample.lastSavedUtcTicks = now.Ticks;
            long repeated = CalculateOfflineReward(sample, now);
            sample.lastSavedUtcTicks = now.AddMinutes(10).Ticks;
            long clockBackwards = CalculateOfflineReward(sample, now);
            sample.lastSavedUtcTicks = now.AddHours(-1).Ticks;
            sample.appliances.stations = 3;
            sample.appliances.workers = 1;
            long oneWorker = CalculateOfflineReward(sample, now);
            sample.appliances.workers = 3;
            long threeWorkers = CalculateOfflineReward(sample, now);
            // Extra benches draw more customers (DemandFactor), but without staff they stay idle: income must grow with workers.
            bool staffBound = oneWorker >= firstHour && threeWorkers > oneWorker;
            bool passed = firstHour > 0 && Math.Abs(capped - 2 * firstHour) <= 1 && repeated == 0 && clockBackwards == 0 && staffBound;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity offline test: hour=" + firstHour + ", capped=" + capped + ", replay=" + repeated + ", clockBackwards=" + clockBackwards + ", staffBound=" + staffBound);
            Application.Quit(passed ? 0 : 1);
        }

        // Offline income uses the same shop data and rules as live play, at EconomyRules.OfflineEfficiency.
        private static long CalculateOfflineReward(GameSave data, DateTime nowUtc)
        {
            if (data.lastSavedUtcTicks <= 0 || data.lastSavedUtcTicks > nowUtc.Ticks) return 0;
            EnsureOfflineTuning();
            double seconds = (nowUtc.Ticks - data.lastSavedUtcTicks) / (double)TimeSpan.TicksPerSecond;
            return CityRules.ScaleReward(EconomyRules.OfflineReward(new[] { data.appliances, data.phones, data.computers, data.bicycles }, offlineTuning, seconds), data.cityIndex);
        }

        private static void EnsureOfflineTuning()
        {
            if (offlineTuning == null)
            {
                string[] keys = { "appliances", "phones", "computers", "bicycles" };
                offlineTuning = new ShopTuning[keys.Length];
                for (int i = 0; i < keys.Length; i++)
                {
                    ShopDefinition definition = Resources.Load<ShopDefinition>("ShopDefinitions/" + keys[i]);
                    if (definition == null) throw new InvalidOperationException("Missing shop definition: " + keys[i]);
                    offlineTuning[i] = definition.ToTuning();
                }
            }
        }

        private int CheckMissions()
        {
            if (smokeMode && !missionTestMode && !progressionTestMode) return 0;
            int totalReward = 0;
            bool contractChest = false;
            while (save.mission < MissionRewards.Length && MissionComplete(save.mission))
            {
                int reward = MissionRewards[save.mission];
                PlayerProfileStats.CreditCoins(save, reward);
                totalReward += reward;
                save.mission++;
                if (save.mission == MissionRewards.Length) save.contractStartJobs = TotalSavedJobs();
            }
            if (save.mission >= MissionRewards.Length && save.contractTier < 1000000)
            {
                long jobs = TotalSavedJobs();
                long needed = ContractGoal(save.contractTier);
                if (jobs - save.contractStartJobs >= needed)
                {
                    int reward = ContractReward(save.contractTier);
                    PlayerProfileStats.CreditCoins(save, reward);
                    totalReward += reward;
                    save.contractTier++;
                    save.contractStartJobs += needed;
                    if (save.contractTier % 3 == 0) save.diamonds += 2;
                    if (save.contractTier % 5 == 0 && !smokeMode && !economyMode) { AddChest(BoxRules.Gold, 1, true); contractChest = true; }
                }
            }
            if (totalReward > 0)
            {
                Notice(T("missionComplete") + " +" + totalReward + " " + T("coins") + (contractChest ? "  +  " + ChestName(BoxRules.Gold) + " " + CHT("added") : ""));
                if (!smokeMode && !renderMode)
                {
                    PlaySound(milestoneSound);
                    Celebrate();
                }
            }
            return totalReward;
        }

        private long TotalSavedJobs() { return (long)save.applianceJobs + save.phoneJobs + save.computerJobs + save.bicycleJobs; }
        private static long ContractGoal(int tier) { return EconomyRules.ContractGoal(tier); }
        private static int ContractReward(int tier) { return EconomyRules.ContractReward(tier); }

        private bool MissionComplete(int mission)
        {
            switch (mission)
            {
                case 0: return save.applianceJobs >= 3;
                case 1: return save.appliances.stations >= 2;
                case 2: return save.phones.unlocked;
                case 3: return save.phoneJobs >= 5;
                case 4: return save.phones.stations >= 2;
                case 5: return save.computers.unlocked;
                case 6: return save.computerJobs >= 5;
                default: return false;
            }
        }

        private string MissionText()
        {
            if (save.mission >= MissionRewards.Length)
            {
                long done = Math.Max(0, TotalSavedJobs() - save.contractStartJobs);
                return T("contract") + " " + (save.contractTier + 1) + ": " + Math.Min(done, ContractGoal(save.contractTier)) + "/" + ContractGoal(save.contractTier) + "  +" + ContractReward(save.contractTier) + (save.bicycles.unlocked ? "" : "  |  " + T("unlockBike"));
            }
            string goal;
            string progress;
            switch (save.mission)
            {
                case 0: goal = T("missionAppliances"); progress = Mathf.Min(3, save.applianceJobs) + "/3"; break;
                case 1: goal = T("missionSecondWorker"); progress = Mathf.Min(2, save.appliances.stations) + "/2"; break;
                case 2: goal = T("missionPhones"); progress = (save.phones.unlocked ? "1" : "0") + "/1"; break;
                case 3: goal = T("missionPhoneJobs"); progress = Mathf.Min(5, save.phoneJobs) + "/5"; break;
                case 4: goal = T("missionPhoneWorker"); progress = Mathf.Min(2, save.phones.stations) + "/2"; break;
                case 5: goal = T("missionComputers"); progress = (save.computers.unlocked ? "1" : "0") + "/1"; break;
                default: goal = T("missionLaptopJobs"); progress = Mathf.Min(5, save.computerJobs) + "/5"; break;
            }
            return T("missionPrefix") + " " + goal + "  " + progress + "  +" + MissionRewards[save.mission];
        }

        private IEnumerator RenderTest()
        {
            float settleSeconds = ShotName() == "07-sandik-acilis" ? 2.4f : ShotName() == "28-vida-avi" ? 4f : ShotName() != null ? 15f : 30f;
            yield return new WaitForSecondsRealtime(settleSeconds);
            if (takeoffPlane != null && Array.IndexOf(Environment.GetCommandLineArgs(), "--render-plane") >= 0)
            {
                takeoffClock = 3f;
                TickCity(0f);
            }
            Camera camera = Camera.main;
                int width = Screen.width;
                int height = Screen.height;
            RenderTexture target = new RenderTexture(width, height, 24);
            Texture2D pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            bool passed = false;
            try
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Screenshots"));
                Directory.CreateDirectory(folder);
                string path = ShotName() != null ? Path.Combine(folder, ShotName() + ".png") : Path.Combine(folder, renderSettingsMode ? "unity-settings-0.10.6.png" : renderUpgradesMode ? "unity-upgrades-0.10.9.png" : renderRenovationMode ? "unity-renovation-0.10.6.png" : renderPortraitMode ? "unity-portrait-0.11.0.png" : renderGoalsMode ? "unity-goals-0.10.4.png" : renderProfileMode ? "unity-profile-0.10.3.png" : renderEndgameMode ? "unity-endgame-0.9.5.png" : renderSafeAreaMode ? "unity-safe-area-0.9.5.png" : renderComputerMode ? "unity-computer-0.9.5.png" : "unity-offscreen-0.9.5.png");
                File.WriteAllBytes(path, pixels.EncodeToPNG());
                Debug.Log("PASS Unity render test: " + path);
                passed = true;
                AuditTextFit(ShotName() ?? Path.GetFileNameWithoutExtension(path));
            }
            catch (Exception error) { Debug.LogError("FAIL Unity render test: " + error); }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = null;
                Destroy(target);
                Destroy(pixels);
            }
            // --burst N: N-1 more frames, half a second apart (name-02.png ...), to judge how people move.
            int burst = 0;
            if (passed && ShotName() != null && int.TryParse(ArgAfter("--burst"), out burst))
            {
                string burstFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Screenshots"));
                for (int k = 2; k <= burst && passed; k++)
                {
                    yield return new WaitForSecondsRealtime(0.5f);
                    passed = CaptureFrame(Path.Combine(burstFolder, ShotName() + "-" + k.ToString("00") + ".png"));
                }
            }
            Application.Quit(passed ? 0 : 1);
        }

        private bool CaptureFrame(string path)
        {
            Camera camera = Camera.main;
            // --capture-size 1290x2796 renders store-size frames from a smaller window of the same shape.
            int width = Screen.width, height = Screen.height;
            string[] size = (ArgAfter("--capture-size") ?? "").Split('x');
            if (size.Length == 2 && int.TryParse(size[0], out int w) && int.TryParse(size[1], out int h) && w > 0 && h > 0) { width = w; height = h; }
            RenderTexture target = new RenderTexture(width, height, 24) { antiAliasing = 4 };
            Texture2D pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            CanvasScaler scaler = canvas != null ? canvas.GetComponent<CanvasScaler>() : null;
            CanvasScaler.ScaleMode oldMode = scaler != null ? scaler.uiScaleMode : CanvasScaler.ScaleMode.ConstantPixelSize;
            float oldFactor = scaler != null ? scaler.scaleFactor : 1f;
            try
            {
                if (scaler != null && width != Screen.width)
                {
                    float uiScale = canvas.scaleFactor * width / (float)Screen.width;
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = uiScale;
                }
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                System.IO.File.WriteAllBytes(path, pixels.EncodeToPNG());
                return true;
            }
            catch (Exception error) { Debug.LogError("FAIL burst frame: " + error); return false; }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = null;
                if (scaler != null && width != Screen.width) { scaler.uiScaleMode = oldMode; scaler.scaleFactor = oldFactor; Canvas.ForceUpdateCanvases(); }
                Destroy(target);
                Destroy(pixels);
            }
        }


        private void Update()
        {
            if (Debug.isDebugBuild && Application.isMobilePlatform && Time.realtimeSinceStartup >= nextMobileDiagnostic)
            {
                nextMobileDiagnostic = Time.realtimeSinceStartup + 10f;
                Debug.Log("MOBILE_HEARTBEAT frame=" + Time.frameCount + " timeScale=" + Time.timeScale + " jobs=" + completedJobs + " customers=" + customers.Count + " gfx=" + SystemInfo.graphicsDeviceType);
            }
            UpdateSafeArea();
            TickFirstSessionFunnel(Time.unscaledDeltaTime);
            if (Time.realtimeSinceStartup >= nextConstructionCheck && BuildingInvestment.IsBuilding(save.applianceRenovation))
            {
                nextConstructionCheck = Time.realtimeSinceStartup + 1f;
                if (BuildingInvestment.TryFinish(save, DateTime.UtcNow))
                {
                    constructionCrew.SetActive(false);
                    shops[0].building.GetComponent<RenovationVisualController>().Refresh(save.applianceRenovation);
                    PlaySound(rewardSound);
                    Notice(T("renovationComplete"));
                    Save();
                }
                RequestRefresh();
            }
            if (!smokeMode && !renderMode && Time.realtimeSinceStartup >= nextDailyCheck)
            {
                nextDailyCheck = Time.realtimeSinceStartup + 30f;
                if (DailyMissions.EnsureCurrent(save, DateTime.UtcNow)) { Save(); RefreshAll(); }
            }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (!smokeMode && !renderMode && dt > 0f)
            {
                activeSecondRemainder += Mathf.Min(Time.unscaledDeltaTime, 1f);
                if (activeSecondRemainder >= 1f)
                {
                    save.playSeconds++;
                    activeSecondRemainder -= 1f;
                }
            }
            if (dt <= 0f) return;
            foreach (ShopRuntime shop in shops)
            {
                if (!shop.state.unlocked || ShopUnderConstruction(shop.index)) continue;
                shop.arrivalClock += dt;
                float arrivalInterval = shop.arrivalInterval / EconomyRules.DemandFactor(shop.state) / StyleArrivalFactor(shop) / (shop.index == 0 ? BuildingInvestment.ArrivalFactor(save.applianceRenovation) : 1f) / (float)CampaignRules.DemandMultiplier(save, DateTime.UtcNow);
                if (shop.index == 0 && ShiftRushActive) arrivalInterval *= 0.75f;
                if (CityRules.FeaturedShop(save.cityIndex) == shop.index) arrivalInterval /= CityRules.FeaturedArrivalFactor;
                if (shop.index == 0 && ShiftRunning && save.shiftChoice == 3) arrivalInterval *= 0.85f;
                if (shop.arrivalClock >= arrivalInterval)
                {
                    shop.arrivalClock = 0f;
                    Spawn(shop);
                }
                UpdateStations(shop, dt);
                UpdateHelpers(shop, dt);
                AssignStations(shop);
            }
            UpdateCustomers(dt);
            TickShift(dt);
            TickUrgent();
            if (!smokeMode)
            {
                TickResaleShoppers();
                resaleClock += dt;
                for (int store = 0; store < resaleClerks.Length; store++)
                    if (resaleClerkBusy[store] > 0f && (resaleClerkBusy[store] -= dt) <= 0f) SetAnimation(resaleClerks[store], "Idle");
                if (resaleClock >= 20f)
                {
                    resaleClock -= 20f;
                    long electronics = ResaleIncome(save.city.electronics, 8), furnishings = ResaleIncome(save.city.furnishings, 12);
                    long income = CityRules.ScaleReward(electronics + furnishings, save.cityIndex);
                    income = ApplyFireIncome(income);
                    if (income > 0)
                    {
                        PlayerProfileStats.CreditCoins(save, income); MarkSaveDirty(); RequestRefresh();
                        long electronicsShare = electronics + furnishings > 0 ? income * electronics / (electronics + furnishings) : 0L;
                        ShowResaleSale(0, electronicsShare);
                        ShowResaleSale(1, income - electronicsShare);
                    }
                }
            }
            UpdateCamera(dt);
            TickRepairPrompt();
            RefreshQueueAd();
            SafeTick("Şehir", tickCity, dt);
            SafeTick("Yayalar", tickWalkers, dt);
            SafeTick("Trafik", tickTraffic, dt);
            SafeTick("Gökyüzü", tickSky, dt);
            SafeTick("Hava", tickWeather, dt);
            SafeTick("Ziyaretçiler", tickVisitors, dt);
            SafeTick("Süsler", tickSeasons, dt);
            if (noticeText != null && Time.time > noticeUntil) noticeText.text = "";
            if (noticeToast != null && noticeToast.activeSelf && Time.time > noticeUntil) noticeToast.SetActive(false);
            if (queueSoakMode)
            {
                queueSoakElapsed += dt;
                if (queueSoakElapsed >= 1800f)
                {
                    float longestGap = Mathf.Max(queueSoakLongestGap, queueSoakElapsed - queueSoakLastRepair);
                    bool passed = completedJobs >= 60 && longestGap <= 85f
                        && shops[0].queue.Count <= shops[0].queueLimit && stuckCustomerRecoveries <= 10;
                    Debug.Log((passed ? "PASS" : "FAIL") + " Unity queue soak: seconds=" + queueSoakElapsed.ToString("F0")
                        + " repairs=" + completedJobs + " longestGap=" + longestGap.ToString("F1")
                        + " lost=" + shops[0].lostCustomers + " customers=" + customers.Count + " stuckRecovered=" + stuckCustomerRecoveries);
                    Application.Quit(passed ? 0 : 1);
                }
            }
            if (smokeMode && !queueSoakMode && !smokeChecked && Time.realtimeSinceStartup - smokeStartedAt >= 45f)
            {
                smokeChecked = true;
                int appliances = save.applianceJobs;
                int phones = save.phoneJobs;
                int laptops = save.computerJobs;
                HashSet<ItemKind> seenAppliances = new HashSet<ItemKind>();
                foreach (ItemKind kind in ApplianceItems) if (completedByKind[(int)kind] > 0) seenAppliances.Add(kind);
                int distinctAppliances = seenAppliances.Count;
                bool queuesSafe = true;
                bool assignedUnique = true;
                HashSet<CustomerAgent> assignedCustomers = new HashSet<CustomerAgent>();
                foreach (ShopRuntime shop in shops)
                {
                    queuesSafe &= shop.queue.Count <= shop.queueLimit;
                    foreach (CustomerAgent waiting in shop.queue) assignedUnique &= waiting.station == null;
                    foreach (StationController station in shop.stations)
                        if (station.customer != null) assignedUnique &= assignedCustomers.Add(station.customer) && station.customer.station == station;
                }
                // One bench finishes a job every 12-19 s including the walk, so about 11 fit into the ~214 s of game time this
                // test covers; 8 or more means customers are flowing and nobody is stuck in the crowd.
                // A healthy opening may lose nobody; the queue should create an
                // upgrade incentive without discarding most first-time customers.
                bool openingLossesSafe = phoneSmokeMode || computerSmokeMode || shops[0].lostCustomers <= Math.Max(2, appliances / 2);
                bool passed = completedJobs >= 8 && customers.Count <= MaxCustomers && queuesSafe && assignedUnique && openingLossesSafe && appliances > 0 && distinctAppliances >= 2;
                passed &= repairEffectFrames > 0 && successEffectFrames > 0;
                passed &= computerSmokeMode ? laptops > 0 && phones > 0 : phoneSmokeMode ? phones > 0 && laptops == 0 : phones == 0 && laptops == 0;
                passed &= completedJobs == appliances + phones + laptops && save.coins == 80 + completedJobIncome;
                Debug.Log((passed ? "PASS" : "FAIL") + " Unity " + (computerSmokeMode ? "computer" : phoneSmokeMode ? "phone" : "gameplay") + " smoke: jobs=" + completedJobs + ", coins=" + save.coins + ", customers=" + customers.Count + ", lost=" + shops[0].lostCustomers + ", queuesSafe=" + queuesSafe + ", assignedUnique=" + assignedUnique + ", applianceVariety=" + distinctAppliances + ", phones=" + phones + ", computers=" + laptops + ", repairFx=" + repairEffectFrames + ", successFx=" + successEffectFrames + ", simTime=" + Time.time.ToString("F1") + ", frames=" + Time.frameCount);
                Application.Quit(passed ? 0 : 1);
            }
        }

        // Frequent gameplay events only mark state; disk and UI work is batched here.
        private void LateUpdate()
        {
            if (rewardPopups != null) rewardPopups.Tick();
            TickMonetizationUi();
            TickMiniGame(Time.unscaledDeltaTime);
            TickHints();
            TickQueuePatience();
            TickGuide();
            TickShop();
            TickCustomize(Time.unscaledDeltaTime);
            TickUsta(Time.deltaTime);
            if (tickConstruction == null) tickConstruction = dt => TickConstruction(dt);
            SafeTick("İnşaat", tickConstruction, Time.unscaledDeltaTime);
            TickPerformance();
            SafeTick("Efektler", tickEffects, Time.unscaledDeltaTime);
            SafeTick("Pencereler", tickModals, Time.unscaledDeltaTime);
            TickPhoto();
            TickRatePrompt();
            SafeTick("Ses", tickAmbience, Time.unscaledDeltaTime);
            TickSoundscape();
            if (tickV20 == null) { tickV20 = dt => TickHourglass(); tickBuilders = dt => TickBuilders(dt); }
            if (tickTills != null) SafeTick("Kasa", tickTills, Time.unscaledDeltaTime);
            SafeTick("Kum saati", tickV20, Time.unscaledDeltaTime);
            SafeTick("İnşaatçılar", tickBuilders, Time.unscaledDeltaTime);
            if (tickArcade == null) tickArcade = dt => TickArcade(dt);
            SafeTick("Oyun salonu", tickArcade, Time.unscaledDeltaTime);
            if (saveDirty && Time.unscaledTime >= nextAutoSave)
            {
                nextAutoSave = Time.unscaledTime + 5f;
                Save();
            }
            if (uiRefreshPending && Time.unscaledTime >= nextUiRefresh)
            {
                nextUiRefresh = Time.unscaledTime + 0.15f;
                uiRefreshPending = false;
                RefreshAll();
            }
        }

        private void MarkSaveDirty() { saveDirty = true; }
        private Action<float> tickV20, tickBuilders, tickArcade;

        private void RequestRefresh() { uiRefreshPending = true; }

        // High-DPI phones render the 3D world near 1080p; the UI canvas stays at native resolution.
        // Gives the flat toy-town render some depth: a touch of contrast, a soft glow on bright surfaces, a gentle
        // tone curve and a light vignette. Kept cheap for phones (bloom at quarter resolution, no SSAO).
        private static void AddTownPostEffects(VolumeProfile profile)
        {
            if (profile.TryGet(out ColorAdjustments adjust))
            {
                adjust.contrast.Override(26f);
                adjust.saturation.Override(20f);
                adjust.colorFilter.Override(new Color(1f, 0.985f, 0.95f));
            }
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.4f);
            bloom.scatter.Override(0.6f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.8f));
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(4);
            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);
            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.5f);
        }

        private static void ApplyMobileRenderScale()
        {
            if (Application.isEditor || !Application.isMobilePlatform) return;
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            int longSide = Mathf.Max(Screen.width, Screen.height);
            urp.renderScale = longSide > 1920 ? Mathf.Clamp(1920f / longSide, 0.7f, 1f) : 1f;
        }

        private void SelectShop(int index)
        {
            selectedResaleStore = -1;
            selectedShop = index;
            cameraController.FocusOn(shops[index].center);
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            if (investmentPanel != null) investmentPanel.SetActive(false);
            if (workerPanel != null) workerPanel.SetActive(false);
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            RefreshAll();
        }

        private void FocusResaleStore(int index)
        {
            selectedResaleStore = index;
            cameraController.FocusOn(ResaleCenter(index));
            RefreshAll();
        }

        private void OnWorldTap(Vector2 screenPosition)
        {
            if (TutorialActive || ShiftReportOpen || photoMode || (ratePanel != null && ratePanel.activeSelf)) return;
            if (CustomizePanelOpen() || settingsPanel.activeSelf || goalsPanel.activeSelf || upgradesPanel.activeSelf || workerPanel.activeSelf || rewardsPanel.activeSelf || cityPanel.activeSelf || investmentPanel.activeSelf || cityCelebrationPanel.activeSelf || MonetizationPanelOpen()) return;
            if (ArcadePanelOpen()) return;
            if (TryCollectCashPad(screenPosition) || TryOpenStationPurchasePad(screenPosition)) return;
            if (TryOpenCourierPackage(screenPosition) || TryRescueUrgentFromScreen(screenPosition) || TryOpenArcadeCorner(screenPosition)) return;
            if (TryOpenAdBoard(screenPosition)) return;
            if (cameraController.ZoomedIn && selectedResaleStore < 0
                && (TryTapActiveRepairFromScreen(shops[selectedShop], screenPosition)
                    || TryWelcomeCustomer(shops[selectedShop], screenPosition))) return;
            Ray ray = gameCamera.ScreenPointToRay(screenPosition);
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            if (!ground.Raycast(ray, out float distance)) return;
            Vector3 point = ray.GetPoint(distance);
            foreach (ShopRuntime shop in shops)
            {
                if (Mathf.Abs(point.x - shop.center.x) > 5f || Mathf.Abs(point.z - shop.center.z) > 5f) continue;
                SelectShop(shop.index);
                if (shop.index == 0 && TryRestartBench(point)) return;
                if (TryTapActiveRepair(shop, point)) return;
                // The first tap enters a working shop. Manage remains available in the bottom navigation.
                if (!cameraController.ZoomedIn)
                {
                    cameraController.ZoomToShop(shop.center);
                    if (!shop.state.unlocked && shop.index > 1) Notice(T(shop.titleKey) + " · " + ShopUnlockPrice(shop).ToString("N0") + " " + T("coins"));
                    if (shop.state.unlocked)
                    {
                        if (save.applianceJobs < 3) Notice(save.language == "tr" ? "Tamir sırasında tezgâha dokun: hız ve bahşiş!" : "Tap the bench during a repair for speed and tips!");
                    }
                    else if (shop.index == (!save.phones.unlocked ? 1 : !save.computers.unlocked ? 2 : !save.bicycles.unlocked ? 3 : 4))
                    {
                        upgradesPanel.SetActive(true);
                        RefreshAll();
                    }
                    return;
                }
                if (UsePortraitLayout && shop.index == 0)
                {
                    for (int part = 0; part < renovationMarkers.Length; part++)
                    {
                        if (!renovationMarkers[part].activeSelf || Vector2.Distance(new Vector2(point.x, point.z), new Vector2(renovationMarkerPoints[part].x, renovationMarkerPoints[part].z)) > 0.85f) continue;
                        selectedRenovationPart = (RenovationPart)part;
                        OpenInvestmentPanel();
                        return;
                    }
                }
                if (!shop.state.unlocked)
                {
                    int next = !save.phones.unlocked ? 1 : !save.computers.unlocked ? 2 : !save.bicycles.unlocked ? 3 : 4;
                    if (shop.index == next) { upgradesPanel.SetActive(true); RefreshAll(); }
                    else Notice(T(shop.titleKey) + " · " + ShopUnlockPrice(shop).ToString("N0") + " " + T("coins") + " · " + T("unlockEarlier"));
                    return;
                }
                for (int i = 0; i < shop.state.stations; i++)
                {
                    // Only a tap on the technician himself opens the worker card; the rest of the shop opens upgrades.
                    Vector3 worker = shop.stations[i].position + new Vector3(0f, 0f, 1.35f);
                    if (Vector2.Distance(new Vector2(point.x, point.z), new Vector2(worker.x, worker.z)) > 1.0f) continue;
                    selectedWorker = Mathf.Min(i, shop.state.workers - 1);
                    workerPanel.SetActive(true);
                    RefreshAll();
                    return;
                }
                upgradesPanel.SetActive(true);
                upgradePurchasesWhileOpen = 0;
                RefreshAll();
                return;
            }
            for (int store = 0; store < 2; store++)
            {
                Vector3 storeCenter = ResaleCenter(store);
                if (Mathf.Abs(point.x - storeCenter.x) > 5f || Mathf.Abs(point.z - storeCenter.z) > 5f) continue;
                FocusResaleStore(store);
                OpenResalePanel(store);
                return;
            }
            if (cameraController.ZoomedIn) cameraController.ZoomOut();
        }

        // A short optional action on the real bench; missed timing never penalises idle play.
        private bool tempoTestMode;
        private RectTransform repairPromptRing;
        private Text repairPromptLabel;
        private AudioSource repairTouchSource;

        private static float RepairSecondsForItem(ShopRuntime shop, ItemKind item)
        {
            if (shop.index == 0)
                return Mathf.Clamp(shop.baseRepairSeconds + ItemBonus(item) * 0.07f, 8f, 10f);
            return shop.baseRepairSeconds * ItemTimeMultiplier(item);
        }

        private static bool RepairPromptOpen(StationController station)
        {
            if (station.customer == null || station.customer.phase != CustomerPhase.Repairing) return false;
            if (!station.activeBoosted) return Time.time <= station.activePromptUntil;
            return !station.followUpTapped && station.remaining <= station.total * 0.45f;
        }

        private static Vector3 RepairPromptPosition(StationController station)
        {
            float offset = station.activeBoosted ? 0.4f : -0.35f;
            return station.position + new Vector3(offset, 0.95f, 0f);
        }

        private CustomerAgent WelcomeCandidate(ShopRuntime shop)
        {
            if (Time.time - lastRepairInteraction < 6.5f) return null;
            foreach (CustomerAgent customer in customers)
            {
                if (customer.shop != shop || customer.greeted || customer.vip || customer.urgentSaved) continue;
                if (customer.phase == CustomerPhase.Arriving || customer.phase == CustomerPhase.Queued || customer.phase == CustomerPhase.ToStation)
                    return customer;
            }
            return null;
        }

        private static Vector3 WelcomePosition(CustomerAgent guest)
        {
            return guest.body.transform.position + Vector3.up * 1.35f;
        }

        private bool TryWelcomeCustomer(ShopRuntime shop, Vector2 point)
        {
            CustomerAgent guest = WelcomeCandidate(shop);
            if (guest == null) return false;
            Vector3 screen = gameCamera.WorldToScreenPoint(WelcomePosition(guest));
            if (screen.z <= 0f || ((Vector2)screen - point).sqrMagnitude > 48f * 48f) return false;

            guest.greeted = true;
            guest.queuedSeconds = Mathf.Max(0f, guest.queuedSeconds - 8f);
            EmoteBubble.Show(guest.body, "emote_heart", 1.3f);
            RewardRepairTouch(WelcomePosition(guest), 1, 0.06f);
            return true;
        }

        private float lastRepairInteraction;

        private void TickRepairPrompt()
        {
            StationController prompt = null;
            CustomerAgent welcome = null;
            if (!TutorialActive && !smokeMode && cameraController.ZoomedIn && !AnyPanelOpen() && selectedResaleStore < 0)
            {
                ShopRuntime shop = shops[selectedShop];
                for (int i = 0; i < shop.state.stations; i++)
                {
                    StationController station = shop.stations[i];
                    if (station == stalledStation || !RepairPromptOpen(station)) continue;
                    if (prompt == null || station.remaining < prompt.remaining) prompt = station;
                }
                if (prompt == null) welcome = WelcomeCandidate(shop);
            }

            if (prompt == null && welcome == null)
            {
                if (repairPromptRing != null) repairPromptRing.gameObject.SetActive(false);
                return;
            }
            if (repairPromptRing == null)
            {
                repairPromptRing = UiPart("Repair touch prompt", safeRoot, Vector2.zero, new Vector2(126f, 126f), RingSprite(), Gold);
                repairPromptRing.GetComponent<Image>().raycastTarget = false;
                repairPromptLabel = UiText("Repair touch step", repairPromptRing, Vector2.zero, new Vector2(112f, 52f), 33, Color.white);
                repairPromptLabel.raycastTarget = false;
                // Words like "Selam" / "Söktür" must fit inside the ring: shrink rather than cut.
                repairPromptLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
                repairPromptLabel.resizeTextForBestFit = true;
                repairPromptLabel.resizeTextMinSize = 18;
                repairPromptLabel.resizeTextMaxSize = 33;
                var edge = repairPromptLabel.gameObject.AddComponent<Outline>();
                edge.effectColor = Navy;
                edge.effectDistance = new Vector2(2f, -2f);
            }
            Vector3 world = prompt == null ? WelcomePosition(welcome) : RepairPromptPosition(prompt);
            Vector3 screen = gameCamera.WorldToScreenPoint(world);
            bool visible = screen.z > 0f && RectTransformUtility.RectangleContainsScreenPoint(safeRoot, screen);
            repairPromptRing.gameObject.SetActive(visible);
            if (!visible) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRoot, screen, null, out Vector2 local);
            repairPromptRing.anchoredPosition = local;
            repairPromptRing.GetComponent<Image>().color = prompt == null ? Coral : prompt.activeBoosted ? new Color(0.4f, 1f, 0.82f) : Gold;
            repairPromptRing.localScale = Vector3.one * (1f + 0.065f * Mathf.Sin(Time.time * 8f));
            repairPromptLabel.text = prompt == null ? (save.language == "tr" ? "Selam" : "Greet") : prompt.activeBoosted ? "2/2" : "1/2";
        }

        private void RewardRepairTouch(Vector3 point, int coins, float pitchAdd, string label = "")
        {
            lastRepairInteraction = Time.time;
            PlayerProfileStats.CreditCoins(save, coins);
            MarkSaveDirty();
            RequestRefresh();
            rewardPopups?.Show(point + Vector3.up * 0.86f, label + "+" + coins);
            FlyCoins(point);
            AudioClip clip = timingSound ?? rewardSound;
            if (EffectsOn && !soundscapePaused && !smokeMode && clip != null && save.effectsVolume > 0f)
            {
                if (repairTouchSource == null) repairTouchSource = gameObject.AddComponent<AudioSource>();
                repairTouchSource.pitch = 1f + pitchAdd;
                repairTouchSource.PlayOneShot(clip, 0.25f * Mathf.Clamp01(save.effectsVolume));
            }
            Haptics.Success();
        }

        private bool TryTapActiveRepairFromScreen(ShopRuntime shop, Vector2 point)
        {
            if (!shop.state.unlocked) return false;
            StationController nearest = null;
            float closest = Mathf.Pow(Mathf.Max(MinimumRepairHitPixels, Screen.width * 0.18f) * 0.5f, 2f);
            for (int i = 0; i < shop.state.stations; i++)
            {
                StationController station = shop.stations[i];
                if (station.customer == null || station == stalledStation || !RepairPromptOpen(station)) continue;
                Vector3 screen = gameCamera.WorldToScreenPoint(RepairPromptPosition(station));
                if (screen.z <= 0f) continue;
                float distance = ((Vector2)screen - point).sqrMagnitude;
                if (distance > closest) continue;
                nearest = station;
                closest = distance;
            }
            return nearest != null && TryTapActiveRepair(shop, nearest.position);
        }

        private bool TryTapActiveRepair(ShopRuntime shop, Vector3 point)
        {
            if ((!cameraController.ZoomedIn && !TutorialRepairReady) || !shop.state.unlocked) return false;
            for (int i = 0; i < shop.state.stations; i++)
            {
                StationController station = shop.stations[i];
                if (station.customer == null || station.customer.phase != CustomerPhase.Repairing) continue;
                Vector3 spot = station.position;
                float dx = point.x - spot.x, dz = point.z - spot.z;
                if (dx * dx + dz * dz > 1.5f * 1.5f) continue;
                if (station.activeBoosted && RepairPromptOpen(station))
                {
                    station.followUpTapped = true;
                    station.remaining = Mathf.Max(0.05f, station.remaining - 0.75f);
                    RewardRepairTouch(RepairPromptPosition(station), 2, 0.2f);
                }
                else if (!station.activeBoosted && (RepairPromptOpen(station) || TutorialRepairReady))
                {
                    station.activeBoosted = true;
                    station.activeTip = true;
                    activeRepairStreak = Time.time - lastActiveRepairAt <= 45f ? Math.Min(4, activeRepairStreak + 1) : 1;
                    lastActiveRepairAt = Time.time;
                    station.activeTipTier = activeRepairStreak;
                    station.progressFill.GetComponent<Renderer>().sharedMaterial = MaterialFor(new Color(1f, 0.78f, 0.28f));
                    string label = save.language == "tr" ? "Seri " + activeRepairStreak : "Streak " + activeRepairStreak;
                    // During a shift this tap is what makes the repair count towards the goal: say so.
                    if (ShiftRunning) label = (save.language == "tr" ? "Vardiya +1 · " : "Shift +1 · ") + label;
                    RewardRepairTouch(spot + Vector3.up, 1, 0.07f * activeRepairStreak, label + " · ");
                }
                return true;
            }
            return false;
        }

        private System.Collections.IEnumerator RunTempoTest()
        {
            ShopRuntime shop = shops[0];
            cameraController.ZoomToShop(shop.center);
            cameraController.Snap();
            SeedOpeningQueue();
            // Let shaders and the first queue settle: a cold start used to eat the real-time budget (V37 flake).
            for (int warm = 0; warm < 30; warm++) yield return null;
            Time.timeScale = 4f;
            float now = Time.time;
            float deadline = Time.realtimeSinceStartup + 120f;
            long openingCoins = save.coins;
            float firstGold = -1f, firstRepair = -1f, firstUpgrade = -1f;
            float lastAction = now;
            float longestGap = 0f;
            int touchOne = 0, touchTwo = 0, welcomes = 0;
            bool captured = false;
            while (Time.time - now < 90f && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (firstGold < 0f && save.coins > openingCoins) firstGold = Time.time - now;
                if (firstRepair < 0f && completedJobs > 0) firstRepair = Time.time - now;
                for (int i = 0; i < shop.state.stations; i++)
                {
                    StationController station = shop.stations[i];
                    if (!RepairPromptOpen(station)) continue;
                    if (!captured && repairPromptRing != null && repairPromptRing.gameObject.activeSelf)
                    {
                        yield return new WaitForEndOfFrame();
                        string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../Screenshots/v36-tempo.png"));
                        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                        canvas.renderMode = RenderMode.ScreenSpaceCamera;
                        canvas.worldCamera = gameCamera;
                        canvas.planeDistance = 1f;
                        Canvas.ForceUpdateCanvases();
                        CaptureFrame(path);
                        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                        captured = true;
                    }
                    bool wasBoosted = station.activeBoosted;
                    Vector3 screen = gameCamera.WorldToScreenPoint(RepairPromptPosition(station));
                    OnWorldTap(screen);
                    if (!wasBoosted && station.activeBoosted) touchOne++;
                    else if (wasBoosted && station.followUpTapped) touchTwo++;
                    else continue;
                    longestGap = Mathf.Max(longestGap, Time.time - lastAction);
                    lastAction = Time.time;
                }
                CustomerAgent guest = WelcomeCandidate(shop);
                if (guest != null)
                {
                    OnWorldTap(gameCamera.WorldToScreenPoint(WelcomePosition(guest)));
                    if (guest.greeted)
                    {
                        welcomes++;
                        longestGap = Mathf.Max(longestGap, Time.time - lastAction);
                        lastAction = Time.time;
                    }
                }
                if (shop.state.stations == 1 && firstRepair >= 0f && save.coins >= shop.stationCosts[0])
                {
                    ToggleUpgrades();
                    buttons["station"].onClick.Invoke();
                    if (upgradesPanel.activeSelf) ToggleUpgrades();
                    if (shop.state.stations == 2) firstUpgrade = Time.time - now;
                }
                if (save.tills[0] > 0)
                {
                    CollectTill(0);
                    longestGap = Mathf.Max(longestGap, Time.time - lastAction);
                    lastAction = Time.time;
                }
            }
            longestGap = Mathf.Max(longestGap, Time.time - lastAction);
            bool pass = firstGold >= 0f && firstGold <= 15f && firstRepair >= 0f && firstRepair <= 15f
                && firstUpgrade > 0f && firstUpgrade <= 60f && touchOne >= 5 && touchTwo >= 5
                && longestGap <= 10f && completedJobs >= 8 && captured;
            Debug.Log((pass ? "PASS" : "FAIL") + " Unity tempo test: gold=" + firstGold.ToString("F1")
                + " firstRepair=" + firstRepair.ToString("F1") + " upgrade=" + firstUpgrade.ToString("F1")
                + " firstTouches=" + touchOne + " secondTouches=" + touchTwo + " gap=" + longestGap.ToString("F1")
                + " welcomes=" + welcomes + " jobs=" + completedJobs + " lost=" + shop.lostCustomers);
            Application.Quit(pass ? 0 : 1);
        }

        private void UpdateCamera(float dt)
        {
            cameraController.Tick(dt, smokeMode, UsePortraitLayout);
            if (cameraController.UserPanning) SelectShopUnderCamera();
        }

        // While the player pans, the bottom bar follows the workshop in the middle of the screen.
        private void SelectShopUnderCamera()
        {
            int nearest = NearestPlaceToCamera();
            if (nearest < shops.Length)
            {
                if (selectedShop == nearest && selectedResaleStore < 0) return;
                selectedShop = nearest;
                selectedResaleStore = -1;
            }
            else
            {
                if (selectedResaleStore == nearest - shops.Length) return;
                selectedResaleStore = nearest - shops.Length;
            }
            RequestRefresh();
        }
        private void UpdateSafeArea()
        {
            if (safeRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = renderSafeAreaMode
                ? new Rect(Screen.width * 0.06f, Screen.height * 0.04f, Screen.width * 0.88f, Screen.height * 0.92f)
                : Screen.safeArea;
            if (safe.Equals(lastSafeArea)) return;
            lastSafeArea = safe;
            safeRoot.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            safeRoot.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            safeRoot.offsetMin = Vector2.zero;
            safeRoot.offsetMax = Vector2.zero;
        }

        private bool ValidateSafeAreaLayout()
        {
            Canvas.ForceUpdateCanvases();
            bool inside = safeRoot.anchorMin.x > 0f && safeRoot.anchorMax.x < 1f;
            foreach (string key in new[] { "upgrades", "applianceTab", "phoneTab", "computerTab", "bicycleTab", "station", "speed", "phone", "language" })
            {
                Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(safeRoot, buttons[key].transform);
                inside &= bounds.min.x >= safeRoot.rect.xMin - 2f && bounds.max.x <= safeRoot.rect.xMax + 2f;
                inside &= bounds.min.y >= safeRoot.rect.yMin - 2f && bounds.max.y <= safeRoot.rect.yMax + 2f;
            }
            Debug.Log((inside ? "PASS" : "FAIL") + " Unity safe area layout: left=" + safeRoot.anchorMin.x.ToString("0.00") + ", right=" + safeRoot.anchorMax.x.ToString("0.00"));
            return inside;
        }

        private void OnApplicationPause(bool paused)
        {
            funnelPaused = paused;
            PauseSoundscape(paused);
            MarkSession(!paused);
            if (!smokeMode && !renderMode) ScheduleReminders(paused);
            if (!paused || smokeMode || renderMode) return;
            if (settingsPanel != null && settingsPanel.activeSelf && cityInput != null && nicknameInput != null) CommitNames();
            DailyMissions.EnsureCurrent(save, DateTime.UtcNow);
            Save();
        }
        private void OnApplicationQuit()
        {
            MarkSession(false);
            if (!smokeMode && !renderMode) ScheduleReminders(true);
            if (smokeMode || renderMode) return;
            if (settingsPanel != null && settingsPanel.activeSelf && cityInput != null && nicknameInput != null) CommitNames();
            Save();
        }
        private void OnDestroy()
        {
            if (tutorialShade != null) Destroy(tutorialShade);
            // After a city move the new game object may already use the shared caches; only the last one frees them.
            if (current != null && current != this) return;
            foreach (Material material in materialCache.Values) if (material != null) Destroy(material);
            materialCache.Clear();
            DestroyCityMaterials();
            prototypeMaterial = null;
        }

        private void Load()
        {
            save = new GameSave();
            if (smokeMode || renderMode) return;
            bool hadSave = false;
            try
            {
                string path = Path.Combine(Application.persistentDataPath, SaveFileName);
                GameSave loaded = ReadValidSave(path);
                if (loaded != null) { save = loaded; hadSave = true; }
            }
            catch (Exception error) { Debug.LogWarning("Save load failed: " + error.Message); }
            save.appliances.unlocked = true;
            save.appliances.stations = Mathf.Clamp(save.appliances.stations, 1, MaxStations);
            save.phones.stations = Mathf.Clamp(save.phones.stations, 1, MaxStations);
            save.computers.stations = Mathf.Clamp(save.computers.stations, 1, MaxStations);
            save.bicycles.stations = Mathf.Clamp(save.bicycles.stations, 1, MaxStations);
            foreach (ShopSave state in new[] { save.appliances, save.phones, save.computers, save.bicycles })
                state.workers = Mathf.Clamp(Mathf.Max(state.workers, state.stations), 1, MaxWorkers);
            save.appliances.speedLevel = Mathf.Clamp(save.appliances.speedLevel, 0, EconomyRules.MaxSpeedLevel);
            save.phones.speedLevel = Mathf.Clamp(save.phones.speedLevel, 0, EconomyRules.MaxSpeedLevel);
            save.computers.speedLevel = Mathf.Clamp(save.computers.speedLevel, 0, EconomyRules.MaxSpeedLevel);
            save.bicycles.speedLevel = Mathf.Clamp(save.bicycles.speedLevel, 0, EconomyRules.MaxSpeedLevel);
            save.appliances.queueLevel = Mathf.Clamp(save.appliances.queueLevel, 0, MaxQueueLevel);
            save.phones.queueLevel = Mathf.Clamp(save.phones.queueLevel, 0, MaxQueueLevel);
            save.computers.queueLevel = Mathf.Clamp(save.computers.queueLevel, 0, MaxQueueLevel);
            save.bicycles.queueLevel = Mathf.Clamp(save.bicycles.queueLevel, 0, MaxQueueLevel);
            save.appliances.masteryLevel = Mathf.Clamp(save.appliances.masteryLevel, 0, 1000000);
            save.phones.masteryLevel = Mathf.Clamp(save.phones.masteryLevel, 0, 1000000);
            save.computers.masteryLevel = Mathf.Clamp(save.computers.masteryLevel, 0, 1000000);
            save.bicycles.masteryLevel = Mathf.Clamp(save.bicycles.masteryLevel, 0, 1000000);
            save.mission = Mathf.Clamp(save.mission, 0, MissionRewards.Length);
            if (save.city == null) save.city = new CitySave();
            if (!save.city.completionRewardClaimed) save.city.requirementVersion = CityCompletionService.OldQuarter.requirementVersion;
            if (save.applianceRenovation == null) save.applianceRenovation = new BuildingRenovationSave();
            BuildingInvestment.Normalize(save.applianceRenovation);
            BuildingInvestment.TryFinish(save, DateTime.UtcNow);
            if (save.city.electronics == null) save.city.electronics = new ResaleStoreSave();
            if (save.city.furnishings == null) save.city.furnishings = new ResaleStoreSave();
            SaveSystem.ClampResaleStore(save.city.electronics);
            SaveSystem.ClampResaleStore(save.city.furnishings);
            save.contractTier = Mathf.Clamp(save.contractTier, 0, 1000000);
            save.applianceJobs = Mathf.Max(0, save.applianceJobs);
            save.phoneJobs = Mathf.Max(0, save.phoneJobs);
            save.computerJobs = Mathf.Max(0, save.computerJobs);
            save.bicycleJobs = Mathf.Max(0, save.bicycleJobs);
            save.cityName = SanitizeName(save.cityName);
            save.nickname = SanitizeName(save.nickname);
            save.lastDailyDiamondUtcTicks = Math.Max(0, save.lastDailyDiamondUtcTicks);
            save.totalEarned = Math.Max(0, save.totalEarned);
            save.playSeconds = Math.Max(0, save.playSeconds);
            save.contractStartJobs = Math.Max(0, Math.Min(save.contractStartJobs, TotalSavedJobs()));
            if (!save.phones.unlocked) save.computers.unlocked = false;
            if (!save.computers.unlocked) save.bicycles.unlocked = false;
            if (save.language != "tr" && save.language != "en") save.language = Application.systemLanguage == SystemLanguage.Turkish ? "tr" : "en";
            if (hadSave)
            {
                // Shops with a manager earned while away; the others only filled their till.
                offlineEarned = SplitOfflineIncome(DateTime.UtcNow);
                if (offlineEarned > 0) PlayerProfileStats.CreditCoins(save, offlineEarned);
            }
            DailyMissions.EnsureCurrent(save, DateTime.UtcNow);
            Save();
        }

        private void Save()
        {
            saveDirty = false;
            if (smokeMode || renderMode || progressWiped) return;
            try
            {
                save.lastSavedUtcTicks = DateTime.UtcNow.Ticks;
                string path = Path.Combine(Application.persistentDataPath, SaveFileName);
                WriteSaveFile(path, save);
            }
            catch (Exception error) { Debug.LogWarning("Save write failed: " + error.Message); }
        }

        private static GameSave ReadValidSave(string path)
        {
            return SaveSystem.Load(path, MaxStations, MaxWorkers, MissionRewards.Length);
        }

        private static void WriteSaveFile(string path, GameSave data)
        {
            SaveSystem.Save(path, data);
        }

        private void BuildWorld()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = Application.isMobilePlatform ? ScreenOrientation.Portrait : ScreenOrientation.LandscapeLeft;
            ApplyMobileRenderScale();
            if (Camera.main == null)
            {
                GameObject cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                gameCamera = cameraObject.AddComponent<Camera>();
                gameCamera.backgroundColor = new Color(0.73f, 0.85f, 0.85f);
            }
            else gameCamera = Camera.main;
            UniversalAdditionalCameraData cameraData = gameCamera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            VolumeProfile volumeProfile = Resources.Load<VolumeProfile>("RepairTownVolume");
            if (volumeProfile != null)
            {
                Volume volume = new GameObject("Town colour grade").AddComponent<Volume>();
                volume.isGlobal = true;
                // Work on a copy so the asset on disk keeps only the base grade.
                VolumeProfile graded = Instantiate(volumeProfile);
                AddTownPostEffects(graded);
                volume.sharedProfile = graded;
            }
            cameraController = new CameraController(gameCamera, OnWorldTap);
            cameraController.Configure(UsePortraitLayout);
            if (FindAnyObjectByType<Light>() == null)
            {
                GameObject lightObject = new GameObject("Sun");
                Light light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.3f;
                light.color = new Color(1f, 0.95f, 0.86f);
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.6f;
                lightObject.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.82f, 0.87f, 0.94f);
            RenderSettings.ambientEquatorColor = new Color(0.69f, 0.72f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.47f, 0.44f, 0.40f);
            // Keep the portrait camera over terrain even at its minimum zoom.
            // Flat ground pieces never move; they are static-batched into a few draw calls at the end of BuildWorld.
            cityTier = CityRules.Tier(save.cityIndex);
            Transform ground = new GameObject("Static ground").transform;
            Cube("Ground", new Vector3(16.5f, -0.22f, 10f), new Vector3(230f, 0.4f, 160f), new Color(0.84f, 0.85f, 0.74f), ground);
            Cube("Foreground green", new Vector3(16.5f, 0.005f, -35f), new Vector3(230f, 0.03f, 50f), new Color(0.52f, 0.68f, 0.49f), ground);
            Cube("South pavement", new Vector3(16.5f, 0.02f, SouthWalkZ), new Vector3(229f, 0.08f, SidewalkWidth), CityPaving(), ground);
            Cube("Neighbourhood park", new Vector3(16.5f, 0.005f, 25f), new Vector3(230f, 0.03f, 8f), new Color(0.52f, 0.68f, 0.49f), ground);
            Cube("Park walking path", new Vector3(16.5f, 0.027f, 22.6f), new Vector3(229f, 0.015f, 1.35f), new Color(0.91f, 0.82f, 0.66f), ground);
            Cube("Street", new Vector3(16.5f, 0.01f, -8.0f), new Vector3(229f, 0.07f, 3.9f), CityAsphalt(), ground);
            for (int i = -20; i <= 29; i++) Cube("Street marking", new Vector3(i * 4f, 0.06f, -8.0f), new Vector3(1.8f, 0.03f, 0.07f), Cream, ground);
            Cube("Walkway", new Vector3(16.5f, 0.02f, -4.7f), new Vector3(229f, 0.08f, 3.25f), CityPaving(), ground);
            GameObject pavingJointAsset = Resources.Load<GameObject>("TownArt/PavingJoints");
            if (pavingJointAsset == null) throw new InvalidOperationException("Missing TownArt/PavingJoints model");
            GameObject pavingJoints = Instantiate(pavingJointAsset, Vector3.zero, Quaternion.identity, ground);
            pavingJoints.name = "Paving joints";
            foreach (MeshRenderer renderer in pavingJoints.GetComponentsInChildren<MeshRenderer>(true))
                renderer.sharedMaterial = MaterialFor(Color.Lerp(CityPaving(), Navy, 0.19f));
            for (int stripe = 0; stripe < 6; stripe++)
                Cube("Workshop pedestrian crossing", new Vector3(-8.7f + stripe * 1.15f, 0.065f, -7.95f), new Vector3(0.58f, 0.012f, 2.8f), Cream, ground);
            BuildBackLane(ground);
            BuildStreetNetwork(ground);
            shops = new[]
            {
                CreateShopRuntime(0, "appliances", save.appliances, save.cityIndex),
                CreateShopRuntime(1, "phones", save.phones, save.cityIndex),
                CreateShopRuntime(2, "computers", save.computers, save.cityIndex),
                CreateShopRuntime(3, "bicycles", save.bicycles, save.cityIndex)
            };
            foreach (ShopRuntime shop in shops) { shop.queueLimit = shop.baseQueueLimit + shop.state.queueLevel * 2; BuildShop(shop); }
            BuildConstructionCrew();
            BuildRenovationMarkers();
            BuildWorkshopForecourt();
            BuildResaleStore(0);
            BuildResaleStore(1);
            for (int i = -2; i <= 4; i++)
            {
                Vector3 p = new Vector3(i * 5.5f, 0.1f, 7f);
                Cylinder("Clay planter", p, new Vector3(0.55f, 0.25f, 0.55f), new Color(0.70f, 0.41f, 0.29f));
                Cylinder("Tree trunk", p + new Vector3(0, 0.86f, 0), new Vector3(0.12f, 0.55f, 0.12f), new Color(0.43f, 0.30f, 0.22f));
                Sphere("Tree crown", p + new Vector3(0, 1.73f, 0), new Vector3(1.06f, 0.70f, 0.96f), new Color(0.23f, 0.53f, 0.36f));
                Sphere("Tree canopy left", p + new Vector3(-0.58f, 1.45f, -0.11f), new Vector3(0.65f, 0.59f, 0.69f), new Color(0.33f, 0.66f, 0.43f));
                Sphere("Tree canopy right", p + new Vector3(0.52f, 1.54f, -0.16f), new Vector3(0.64f, 0.59f, 0.68f), new Color(0.27f, 0.60f, 0.38f));
                Sphere("Tree canopy top", p + new Vector3(-0.06f, 2.16f, -0.04f), new Vector3(0.72f, 0.49f, 0.68f), new Color(0.36f, 0.70f, 0.47f));
                Vector3 garden = p + new Vector3(2.45f, 0f, 0f);
                Sphere("Flower bed foliage", garden + new Vector3(0, 0.20f, 0), new Vector3(0.78f, 0.35f, 0.60f), new Color(0.24f, 0.55f, 0.39f));
                for (int flower = 0; flower < 5; flower++)
                {
                    float angle = flower * 2.4f;
                    Vector3 bloom = garden + new Vector3(Mathf.Cos(angle) * 0.43f, 0.48f, Mathf.Sin(angle) * 0.30f);
                    Sphere("Flower", bloom, new Vector3(0.15f, 0.09f, 0.15f), flower % 2 == 0 ? new Color(1f, 0.73f, 0.42f) : new Color(0.98f, 0.55f, 0.59f));
                    Sphere("Flower center", bloom + new Vector3(0, 0.055f, 0), new Vector3(0.055f, 0.025f, 0.055f), Cream);
                }
            }
            for (int i = -1; i <= 3; i++)
            {
                Vector3 lamp = new Vector3(i * 10f, 0, -5.8f);
                Cylinder("Streetlamp post", lamp + new Vector3(0, 1.25f, 0), new Vector3(0.08f, 1.25f, 0.08f), Navy);
                Sphere("Streetlamp globe", lamp + new Vector3(0, 2.55f, 0), new Vector3(0.48f, 0.48f, 0.48f), new Color(1f, 0.91f, 0.62f));
            }
            BuildNeighbourhoodDressing();
            StaticBatchingUtility.Combine(ground.gameObject);
            // Optional systems: each is recorded, skipped in safe mode, and cannot stop the start-up.
            BootStep("city", BuildCity);
            BootMark("core:world");
            BootStep("district", BuildDistrict);
            BootStep("nightSigns", BuildNightSigns);
            BootStep("farScenery", BuildFarScenery);
            BootStep("walkers", BuildWalkers);
            BootStep("traffic", BuildTraffic);
            BootStep("visitors", BuildVisitors);
            ReadFinishFlags();
            BootStep("sky", BuildSky);
            BootStep("weather", BuildWeather);
            BootStep("seasons", BuildSeasons);
            BootStep("ambience", BuildAmbience);
            BootStep("weatherVeil", BuildWeatherVeil);
            BootStep("occlusion", ChooseAmbientOcclusion);
            BootMark("core:worldEnd");
            ScheduleReminders(false);
            ApplyGraphicsQuality();
        }

        private static ShopRuntime CreateShopRuntime(int index, string titleKey, ShopSave state, int cityIndex)
        {
            ShopDefinition definition = Resources.Load<ShopDefinition>("ShopDefinitions/" + titleKey);
            if (definition == null || !definition.IsValid(titleKey))
                throw new InvalidOperationException("Missing or invalid shop definition: " + titleKey);
            return new ShopRuntime
            {
                index = index,
                titleKey = definition.titleKey,
                center = ShopCenter(index),
                color = definition.color,
                arrivalInterval = definition.arrivalInterval,
                baseRepairSeconds = definition.baseRepairSeconds,
                reward = definition.reward,
                baseQueueLimit = definition.baseQueueLimit,
                unlockCost = (int)CityRules.ScaleCost(definition.unlockCost, cityIndex),
                queueCosts = CityRules.ScaleCosts(definition.queueCosts, cityIndex),
                stationCosts = CityRules.ScaleCosts(definition.stationCosts, cityIndex),
                speedCosts = CityRules.ScaleCosts(definition.speedCosts, cityIndex),
                state = state
            };
        }

        private void BuildWorkshopForecourt()
        {
            // The arrival area reads as a working neighbourhood even before the first upgrade.
            Vector3 drop = new Vector3(-11.0f, 0f, -3.7f);
            Cube("Delivery bay painted pad", drop + new Vector3(0, 0.085f, 0), new Vector3(1.8f, 0.012f, 1.45f), new Color(0.34f, 0.68f, 0.66f));
            PlaceSizedModel("KenneyFurniture/cardboardBoxOpen", "Arriving repair parcel", drop + new Vector3(-0.36f, 0.35f, 0.15f), new Vector3(0.65f, 0.55f, 0.55f), -12f, null);
            PlaceSizedModel("KenneyFurniture/cardboardBoxClosed", "Parcel ready for collection", drop + new Vector3(0.42f, 0.26f, -0.22f), new Vector3(0.48f, 0.42f, 0.48f), 15f, null);
            Cylinder("Delivery bay bollard", drop + new Vector3(-1.1f, 0.35f, -0.85f), new Vector3(0.11f, 0.35f, 0.11f), Coral);
            Cylinder("Delivery bay bollard", drop + new Vector3(1.1f, 0.35f, -0.85f), new Vector3(0.11f, 0.35f, 0.11f), Coral);
            Vector3 garden = new Vector3(-1.0f, 0f, -5.85f);
            PlaceSizedModel("KenneyFurniture/pottedPlant", "Forecourt greenery", garden + new Vector3(0, 0.59f, 0), new Vector3(1.0f, 1.15f, 1.0f), 0f, null);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -3.1f : 2.4f;
                PlaceSizedModel("KenneyFurniture/bench", "Neighbourhood waiting bench", new Vector3(x, 0.44f, -5.85f), new Vector3(1.35f, 0.83f, 0.62f), 0f, null);
            }
        }

        private void BuildConstructionCrew()
        {
            constructionCrew = new GameObject("Workshop construction crew");
            Vector3[] positions = { new Vector3(-8.2f, 0.06f, -2.8f), new Vector3(-2.8f, 0.06f, -2.6f) };
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject builder = CreatePerson("Builder " + (i + 1), positions[i], i == 0 ? new Color(0.98f, 0.69f, 0.24f) : Teal, constructionCrew.transform, out _, out _, out _, out _);
                builder.transform.rotation = Quaternion.Euler(0f, 150f + i * 35f, 0f);
                AttachBuilderHelmet(builder);
                SetAnimation(builder.GetComponentInChildren<Animator>(), "Repair");
            }
            constructionCrew.SetActive(BuildingInvestment.IsBuilding(save.applianceRenovation));
        }

        private void SeedOpeningQueue()
        {
            ShopRuntime first = shops[0];
            for (int i = 0; i < 3; i++)
            {
                int count = customers.Count;
                Spawn(first);
                if (customers.Count == count) break;
                CustomerAgent customer = customers[customers.Count - 1];
                customer.PlaceAt(first.queuePoints[first.queue.Count - 1]);
                customer.phase = CustomerPhase.Queued;
            }
        }

        private void BuildResaleStore(int index)
        {
            Vector3 c = ResaleCenter(index);
            Color accent = index == 0 ? Teal : new Color(0.73f, 0.52f, 0.31f);
            GameObject building = new GameObject(index == 0 ? "Used electronics store" : "Used furnishings store");
            resaleBuildings[index] = building;
            Transform root = building.transform;
            Cube("Foundation", c + new Vector3(0, 0.02f, 0.9f), new Vector3(9.5f, 0.28f, 7.3f), new Color(0.69f, 0.65f, 0.57f), root);
            Cube("Store floor", c + new Vector3(0, 0.18f, 0.9f), new Vector3(9.2f, 0.08f, 7f), new Color(0.87f, 0.83f, 0.72f), root);
            Cube("Back wall", c + new Vector3(0, 1.6f, 4.4f), new Vector3(9.2f, 3.2f, 0.24f), Color.Lerp(accent, Cream, 0.65f), root);
            Cube("Left low wall", c + new Vector3(-4.45f, 0.72f, 1.6f), new Vector3(0.28f, 1.4f, 5.7f), accent, root);
            Cube("Right low wall", c + new Vector3(4.45f, 0.72f, 1.6f), new Vector3(0.28f, 1.4f, 5.7f), accent, root);
            StripedAwning(c, accent, root);
            TextMesh text = BuildFacadeSign(root, c + new Vector3(0f, 2.64f, 3.98f), accent);
            text.gameObject.name = "Resale store sign";
            resaleSigns[index] = text;
            PlaceSizedModel("KenneyFurniture/bookcaseOpenLow", "Display shelving", c + new Vector3(-2.7f, 0.98f, 3.75f), new Vector3(2.1f, 1.5f, 0.72f), 0f, root);
            PlaceSizedModel(index == 0 ? "KenneyFurniture/televisionModern" : "KenneyFurniture/lampRoundFloor", "Featured secondhand item", c + new Vector3(1.2f, 0.76f, 2.5f), index == 0 ? new Vector3(1.8f, 1.15f, 0.65f) : new Vector3(0.7f, 1.6f, 0.7f), 0f, root);
            PlaceSizedModel("KenneyFurniture/sideTableDrawers", "Store checkout", c + new Vector3(3.05f, 0.64f, 0.55f), new Vector3(1.25f, 0.9f, 0.85f), 0f, root);
            PlaceSizedModel(index == 0 ? "KenneyFurniture/bookcaseOpenLow" : "KenneyFurniture/bookcaseClosed", "Second display shelving", c + new Vector3(2.8f, 0.98f, 3.75f), new Vector3(2.1f, 1.5f, 0.72f), 0f, root);
            PlaceSizedModel("KenneyFurniture/sideTableDrawers", "Center display table", c + new Vector3(-0.65f, 0.62f, 1.95f), new Vector3(1.45f, 0.85f, 0.9f), 0f, root);
            PlaceSizedModel(index == 0 ? "KenneyFurniture/radio" : "KenneyFurniture/lampRoundFloor", "Center featured item", c + new Vector3(-0.65f, 1.26f, 1.95f), index == 0 ? new Vector3(0.95f, 0.5f, 0.48f) : new Vector3(0.55f, 1.25f, 0.55f), 18f, root);
            PlaceSizedModel(index == 0 ? "KenneyFurniture/televisionVintage" : "KenneyFurniture/sideTableDrawers", "Side featured item", c + new Vector3(-2.9f, 0.62f, 2.2f), index == 0 ? new Vector3(1.3f, 0.95f, 0.65f) : new Vector3(1.05f, 0.85f, 0.8f), -10f, root);
            PlaceSizedModel(index == 0 ? "KenneyFurniture/computerKeyboard" : "KenneyFurniture/books", "Small resale item", c + new Vector3(-0.65f, 1.43f, 1.76f), new Vector3(0.68f, 0.18f, 0.38f), 8f, root);
            PlaceSizedModel("KenneyFurniture/pottedPlant", "Resale shop greenery", c + new Vector3(-4.0f, 0.63f, -1.68f), new Vector3(0.65f, 1.2f, 0.65f), 0f, root);
            for (int paving = 0; paving < 4; paving++)
                Cube("Interior floor seam", c + new Vector3(-3.3f + paving * 2.2f, 0.228f, 0.9f), new Vector3(0.018f, 0.006f, 6.8f), new Color(0.72f, 0.68f, 0.57f), root);
            for (int paving = 0; paving < 3; paving++)
                Cube("Interior floor seam", c + new Vector3(0f, 0.229f, -1.2f + paving * 2.2f), new Vector3(9.1f, 0.006f, 0.018f), new Color(0.72f, 0.68f, 0.57f), root);
            for (int stage = 0; stage < 3; stage++)
            {
                GameObject detail = new GameObject("Store upgrade display " + (stage + 1));
                detail.transform.SetParent(root, false);
                resaleDetails[index, stage] = detail;
                // Each shelf upgrade adds a display: a plinth on the floor with a repaired item on top.
                Vector3 plinth = c + new Vector3(-1.3f + stage * 1.4f, 0.34f, 0.85f);
                SoftCube("Display plinth", plinth, new Vector3(1.05f, 0.24f, 0.75f), Color.Lerp(accent, Cream, 0.45f), detail.transform);
                PlaceSizedModel(stage == 0 ? "KenneyFurniture/cardboardBoxClosed" : stage == 1 ? "KenneyFurniture/televisionVintage" : "KenneyFurniture/radio", "Resale inventory", plinth + new Vector3(0f, 0.445f, 0f), new Vector3(0.9f, 0.65f, 0.6f), stage * 12f, detail.transform);
            }
            GameObject clerk = CreatePerson("Store clerk", c + new Vector3(3.05f, 0.22f, 1.59f), accent, root, out _, out _, out _, out _, 4 + index * 5);
            clerk.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            resaleClerks[index] = clerk.GetComponentInChildren<Animator>();
            // Each shopper browses a clear lane in front of the furniture and checkout.
            for (int k = 0; k < resaleShoppers.GetLength(1); k++)
            {
                Vector3 entrance = c + new Vector3(3.05f - k * 2.9f, 0.22f, -1.9f);
                Vector3 browsing = entrance + Vector3.forward * (k == 1 ? 0.68f : 1.12f);
                GameObject shopper = CreatePerson("Shopper", entrance, accent, root, out _, out _, out _, out _, 1 + index * 3 + k * 2);
                resaleShoppers[index, k] = new ResaleShopper
                {
                    body = shopper.transform,
                    animator = shopper.GetComponentInChildren<Animator>(),
                    entrance = entrance,
                    browsing = browsing,
                    clock = k * 2.7f + index
                };
            }
            GameObject lot = new GameObject("Locked resale lot");
            resaleLots[index] = lot;
            Cube("Empty store plot", c + new Vector3(0, 0.10f, 0.9f), new Vector3(9.4f, 0.25f, 7.1f), Color.Lerp(accent, Cream, 0.72f), lot.transform);
            Cube("Construction supplies", c + new Vector3(-1.6f, 0.38f, 1.4f), new Vector3(2.7f, 0.54f, 1.3f), new Color(0.62f, 0.47f, 0.31f), lot.transform);
            DressConstructionLot(c, lot.transform, 4 + index, accent);
            RefreshResaleStoreVisual(index);
        }

        private void RefreshResaleStoreVisual(int index)
        {
            ResaleStoreSave store = index == 0 ? save.city.electronics : save.city.furnishings;
            if (resaleBuildings[index] == null) return;
            resaleBuildings[index].SetActive(store.unlocked);
            resaleLots[index].SetActive(!store.unlocked);
            for (int stage = 0; stage < 3; stage++) resaleDetails[index, stage].SetActive(store.shelves > stage);
            // One shopper when the store opens, a second at level 3 and a third at level 6.
            int shoppers = Mathf.Clamp(1 + (store.shelves + store.storage + store.sales) / 3, 1, 3);
            for (int k = 0; k < 3; k++)
                if (resaleShoppers[index, k] != null) resaleShoppers[index, k].body.gameObject.SetActive(k < shoppers);
        }

        private sealed class ResaleShopper
        {
            public Transform body;
            public Animator animator;
            public Vector3 entrance;
            public Vector3 browsing;
            public float clock;
        }

        private void TickResaleShoppers()
        {
            for (int store = 0; store < resaleShoppers.GetLength(0); store++)
            for (int slot = 0; slot < resaleShoppers.GetLength(1); slot++)
            {
                ResaleShopper shopper = resaleShoppers[store, slot];
                if (shopper == null || !shopper.body.gameObject.activeInHierarchy) continue;

                shopper.clock = Mathf.Repeat(shopper.clock + Time.deltaTime, 9f);
                float approach = Mathf.Clamp01((shopper.clock - 1f) / 1.25f);
                float leave = Mathf.Clamp01((shopper.clock - 5.5f) / 1.25f);
                bool leaving = leave > 0f && leave < 1f;
                bool walking = leaving || (approach > 0f && approach < 1f);
                shopper.body.position = Vector3.Lerp(shopper.entrance, shopper.browsing, approach - leave);
                Quaternion facing = Quaternion.Euler(0f, leaving ? 180f : 0f, 0f);
                shopper.body.rotation = Quaternion.Slerp(shopper.body.rotation, facing, Mathf.Min(1f, Time.deltaTime * 10f));
                SetAnimation(shopper.animator, walking ? "Walk" : "Idle");
            }
        }

        private long ResaleIncomeScaled(int index)
        {
            return CityRules.ScaleReward(index == 0 ? ResaleIncome(save.city.electronics, 8) : ResaleIncome(save.city.furnishings, 12), save.cityIndex);
        }

        // Every 20 s sale: a "+gold" pop at the till, coins flying to the counter and the clerk ringing it up.
        private void ShowResaleSale(int index, long amount)
        {
            if (amount <= 0 || resaleBuildings[index] == null || !resaleBuildings[index].activeInHierarchy) return;
            Vector3 till = ResaleCenter(index) + new Vector3(3.05f, 1.3f, 0.55f);
            // The store panel sits low with the store in view above it, so the sale still shows.
            if (rewardPopups != null && (!AnyPanelOpen() || ResalePanelOpen())) rewardPopups.Show(till + new Vector3(0f, 1.7f, 0f), "+" + CityRules.Compact(amount));
            FlyCoins(till);
            if (resaleClerks[index] != null) { SetAnimation(resaleClerks[index], "Repair"); resaleClerkBusy[index] = 1.6f; }
        }

        private void BuildShop(ShopRuntime shop)
        {
            Vector3 c = shop.center;
            shop.building = new GameObject(shop.titleKey + " workshop");
            Color wall = Color.Lerp(shop.color, Cream, 0.48f);
            Color trim = Color.Lerp(shop.color, Color.white, 0.22f);
            if (shop.index == 0) PlaceWorkshopArtPrefab("ApplianceShell", c, shop.building.transform);
            else
            {
                SoftCube("Raised foundation", c + new Vector3(0, 0.01f, 0.9f), new Vector3(9.5f, 0.26f, 7.3f), new Color(0.72f, 0.67f, 0.59f), shop.building.transform);
                Cube("Floor", c + new Vector3(0, 0.15f, 0.9f), new Vector3(9.2f, 0.08f, 7f), ShopFloorColor(shop.index), shop.building.transform);
            }
            if (shop.index == 3)
            {
                for (int rail = 0; rail < 3; rail++)
                    Cube("Open workshop rear rail", c + new Vector3(0, 0.55f + rail * 0.55f, 4.4f), new Vector3(9.2f, 0.08f, 0.10f), Navy, shop.building.transform);
                for (int post = 0; post < 5; post++)
                    Cylinder("Open workshop rear post", c + new Vector3(-4.4f + post * 2.2f, 1.35f, 4.4f), new Vector3(0.07f, 1.35f, 0.07f), Navy, shop.building.transform);
            }
            else if (shop.index != 0) Cube("Back wall", c + new Vector3(0, 1.6f, 4.4f), new Vector3(9.2f, 3.2f, 0.32f), wall, shop.building.transform);
            if (shop.index == 3)
            {
                for (int side = 0; side < 2; side++)
                {
                    float x = c.x + (side == 0 ? -4.45f : 4.45f);
                    for (int rail = 0; rail < 2; rail++)
                        Cube("Open side rail", new Vector3(x, 0.6f + rail * 0.65f, c.z + 1.6f), new Vector3(0.1f, 0.08f, 5.7f), Navy, shop.building.transform);
                }
            }
            else if (shop.index != 0)
            {
                Cube("Left cutaway wall", c + new Vector3(-4.45f, 0.75f, 1.6f), new Vector3(0.3f, 1.5f, 5.7f), wall, shop.building.transform);
                Cube("Right cutaway wall", c + new Vector3(4.45f, 0.75f, 1.6f), new Vector3(0.3f, 1.5f, 5.7f), wall, shop.building.transform);
            }
            SoftCube("Left wall cap", c + new Vector3(-4.45f, 1.54f, 1.6f), new Vector3(0.43f, 0.12f, 5.8f), trim, shop.building.transform);
            SoftCube("Right wall cap", c + new Vector3(4.45f, 1.54f, 1.6f), new Vector3(0.43f, 0.12f, 5.8f), trim, shop.building.transform);
            SoftCube("Roof rim", c + new Vector3(0, 3.28f, 4.25f), new Vector3(9.6f, 0.34f, 0.72f), trim, shop.building.transform);
            for (int panel = 0; panel < 12; panel++)
            {
                float x = -4.4f + panel * 0.8f;
                Color canopyColor = panel % 2 == 0 ? Color.Lerp(shop.color, Cream, 0.15f) : Cream;
                GameObject awning = new GameObject("Curved striped awning panel", typeof(MeshFilter), typeof(MeshRenderer));
                awning.transform.SetParent(shop.building.transform);
                awning.transform.position = c + new Vector3(x, 3.43f, 4.24f);
                awning.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.CurvedAwningPanel();
                awning.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(canopyColor);
            }
            if (shop.index == 3)
            {
                for (int support = 0; support < 4; support++)
                    Cylinder("Canopy support", c + new Vector3(support % 2 == 0 ? -4.1f : 4.1f, 1.55f, support < 2 ? -1.4f : 4.1f), new Vector3(0.10f, 1.55f, 0.10f), Navy, shop.building.transform);
            }
            SoftCube("Back plinth", c + new Vector3(0, 0.34f, 4.15f), new Vector3(8.9f, 0.35f, 0.1f), trim, shop.building.transform);
            SoftCube("Back wall accent", c + new Vector3(0, 2.55f, 4.17f), new Vector3(9.2f, 0.12f, 0.08f), Cream, shop.building.transform);
            Cylinder("Warm service area inset", c + new Vector3(0, 0.199f, 1.12f), new Vector3(3.90f, 0.006f, 2.22f), new Color(0.84f, 0.81f, 0.70f), shop.building.transform);
            SoftCube("Entrance welcome mat", c + new Vector3(0, 0.206f, -2.02f), new Vector3(2.35f, 0.022f, 0.68f), Color.Lerp(shop.color, Navy, 0.54f), shop.building.transform);
            for (int window = 0; window < (shop.index == 0 || shop.index == 3 ? 0 : 2); window++)
            {
                if (window == 0) continue; // the phone case wall / test monitors take the left window's place
                float x = window == 0 ? -2.8f : 2.8f;
                Cube("Display window frame", c + new Vector3(x, 1.88f, 4.19f), new Vector3(1.62f, 1.48f, 0.1f), Navy, shop.building.transform);
                Cube("Display window glass", c + new Vector3(x, 1.88f, 4.1f), new Vector3(1.42f, 1.28f, 0.06f), new Color(0.47f, 0.73f, 0.78f), shop.building.transform);
                Cube("Window reflection", c + new Vector3(x - 0.34f, 1.9f, 4.045f), new Vector3(0.08f, 0.95f, 0.025f), new Color(0.79f, 0.91f, 0.9f), shop.building.transform);
            }
            TextMesh sign = BuildFacadeSign(shop.building.transform, c + new Vector3(0.14f, 2.68f, 4.02f), shop.color);
            sign.text = ShopSignText(shop.index);
            FitSign(sign);
            shopSigns[shop.index] = sign;
            Sphere("Workshop emblem rim", c + new Vector3(-2.13f, 2.8f, 3.95f), new Vector3(0.68f, 0.68f, 0.12f), Navy, shop.building.transform);
            shop.emblem = Sphere("Workshop emblem enamel", c + new Vector3(-2.13f, 2.8f, 3.85f), new Vector3(0.53f, 0.53f, 0.08f), LogoColors[Mathf.Clamp(save.logoColor, 0, LogoColors.Length - 1)], shop.building.transform).GetComponentInChildren<Renderer>();
            Sphere("Workshop emblem gear", c + new Vector3(-2.13f, 2.8f, 3.77f), new Vector3(0.28f, 0.28f, 0.05f), Cream, shop.building.transform);
            for (int tooth = 0; tooth < 8; tooth++)
            {
                float angle = tooth * Mathf.PI / 4f;
                GameObject gearTooth = SoftCube("Workshop emblem tooth", c + new Vector3(-2.13f + Mathf.Sin(angle) * 0.16f, 2.8f + Mathf.Cos(angle) * 0.16f, 3.74f), new Vector3(0.09f, 0.16f, 0.04f), Cream, shop.building.transform);
                gearTooth.transform.rotation = Quaternion.Euler(0f, 0f, -tooth * 45f);
            }
            Sphere("Workshop emblem hub", c + new Vector3(-2.13f, 2.8f, 3.71f), new Vector3(0.11f, 0.11f, 0.035f), shop.color, shop.building.transform);
            SoftCube("Exterior step", c + new Vector3(0, 0.08f, -2.73f), new Vector3(4.2f, 0.12f, 0.55f), new Color(0.74f, 0.68f, 0.59f), shop.building.transform);
            for (int lamp = 0; lamp < 2; lamp++)
            {
                float x = lamp == 0 ? -2.8f : 2.8f;
                Cylinder("Hanging light", c + new Vector3(x, 2.7f, 1.5f), new Vector3(0.27f, 0.12f, 0.27f), new Color(1f, 0.88f, 0.55f), shop.building.transform);
                Cylinder("Light cord", c + new Vector3(x, 3.04f, 1.5f), new Vector3(0.025f, 0.30f, 0.025f), Navy, shop.building.transform);
            }
            SoftCube("Tool shelf", c + new Vector3(2.9f, 1.55f, 3.85f), new Vector3(2.15f, 0.10f, 0.62f), Navy, shop.building.transform);
            for (int i = 0; i < 3; i++)
                Cube("Workshop decor box", c + new Vector3(2.25f + i * 0.62f, 1.82f, 3.85f), new Vector3(0.44f, 0.45f, 0.43f), i == 1 ? Teal : Cream, shop.building.transform);
            SoftCube("Product display shelf", c + new Vector3(0, 1.5f, 3.65f), new Vector3(4.6f, 0.13f, 0.75f), new Color(0.44f, 0.29f, 0.20f), shop.building.transform);
            if (shop.index == 0)
            {
                DisplayModel(shop, "televisionModern", -1.5f);
                DisplayModel(shop, "kitchenMicrowave", 0f);
                DisplayModel(shop, "washer", 1.5f);
                PlaceSizedModel("KenneyFurniture/bench", "Customer waiting seat", c + new Vector3(3.55f, 0.46f, 0.15f),
                    new Vector3(1.55f, 0.5f, 0.46f), 90f, shop.building.transform);
                PlaceSizedModel("KenneyFurniture/pottedPlant", "Workshop window plant", c + new Vector3(3.65f, 0.54f, 2.25f),
                    new Vector3(0.60f, 0.89f, 0.58f), 0f, shop.building.transform);
            }
            else if (shop.index == 1)
            {
                DisplayPhone(shop, -0.9f, false);
                DisplayPhone(shop, 0.9f, true);
            }
            else if (shop.index == 3)
            {
                PlaceSizedModel("OriginalModels/BicycleCity", "City bicycle display", c + new Vector3(-2.0f, 0.65f, 3.2f), new Vector3(1.65f, 1.3f, 0.55f), 12f, shop.building.transform);
                PlaceSizedModel("OriginalModels/BicycleSport", "Sport bicycle display", c + new Vector3(2.0f, 0.65f, 3.2f), new Vector3(1.65f, 1.3f, 0.55f), -12f, shop.building.transform);
                Cube("Bicycle test lane", c + new Vector3(0, 0.23f, -0.95f), new Vector3(4.8f, 0.035f, 0.75f), new Color(0.30f, 0.48f, 0.42f), shop.building.transform);
                for (int lane = 0; lane < 4; lane++)
                    Cube("Test lane marker", c + new Vector3(-1.9f + lane * 1.25f, 0.255f, -0.95f), new Vector3(0.45f, 0.012f, 0.06f), Cream, shop.building.transform);
            }
            else
            {
                DisplayModel(shop, "laptop", -0.9f);
                DisplayModel(shop, "computerScreen", 0.9f);
            }
            // The phone and computer shops show a case wall and test monitors here instead (BuildShopInterior).
            if (shop.index != 1 && shop.index != 2)
            {
                Cube("Tool pegboard", c + new Vector3(-2.8f, 1.92f, 4.15f), new Vector3(2.1f, 1.05f, 0.12f), new Color(0.64f, 0.51f, 0.37f), shop.building.transform);
                for (int tool = 0; tool < 4; tool++)
                {
                    float x = -3.55f + tool * 0.47f;
                    Cylinder("Pegboard tool", c + new Vector3(x, 1.92f, 4.05f), new Vector3(0.055f, 0.26f + tool % 2 * 0.08f, 0.055f), tool % 2 == 0 ? Navy : new Color(0.82f, 0.62f, 0.36f), shop.building.transform);
                }
            }
            if (shop.index == 0) PlaceWorkshopArtPrefab("ApplianceReception", c, shop.building.transform);
            else
            {
                SoftCube("Counter body", c + new Vector3(-3.7f, 0.59f, -1.1f), new Vector3(0.72f, 1.18f, 1.1f), new Color(0.60f, 0.41f, 0.31f), shop.building.transform);
                SoftCube("Counter worktop", c + new Vector3(-3.7f, 1.22f, -1.1f), new Vector3(0.88f, 0.12f, 1.28f), new Color(0.89f, 0.64f, 0.43f), shop.building.transform);
                SoftCube("Counter front inset", c + new Vector3(-3.7f, 0.63f, -1.67f), new Vector3(0.51f, 0.72f, 0.035f), Color.Lerp(shop.color, Cream, 0.3f), shop.building.transform);
            }
            PlaceSizedModel("KenneyFurniture/sideTableDrawers", "Service drawer unit", c + new Vector3(3.45f, 0.63f, 0.35f), new Vector3(1.05f, 0.85f, 0.75f), 0f, shop.building.transform);
            // The drawer top shows work that belongs to this shop, not an appliance-shop radio everywhere.
            if (shop.index == 0)
                PlaceSizedModel("KenneyFurniture/radio", "Radio awaiting repair", c + new Vector3(3.45f, 1.18f, 0.35f), new Vector3(0.55f, 0.35f, 0.35f), 15f, shop.building.transform);
            else if (shop.index == 1)
                DisplayPhoneAt(c + new Vector3(3.45f, 1.34f, 0.35f), false, 1.2f, shop.building.transform);
            if (shop.index == 0 || shop.index == 2)
            {
                PlaceSizedModel("KenneyFurniture/computerKeyboard", "Diagnostic keyboard", c + new Vector3(3.45f, 1.11f, -0.05f), new Vector3(0.48f, 0.08f, 0.20f), 0f, shop.building.transform);
                PlaceSizedModel("KenneyFurniture/computerMouse", "Diagnostic mouse", c + new Vector3(3.82f, 1.11f, -0.02f), new Vector3(0.12f, 0.06f, 0.19f), 0f, shop.building.transform);
            }
            PlaceSizedModel("KenneyFurniture/bookcaseOpenLow", "Parts shelves", c + new Vector3(3.42f, 0.95f, 2.65f), new Vector3(1.55f, 1.45f, 0.7f), 0f, shop.building.transform);
            PlaceSizedModel("KenneyFurniture/books", "Repair manuals", c + new Vector3(3.42f, 1.44f, 2.58f), new Vector3(0.54f, 0.30f, 0.32f), 0f, shop.building.transform);
            if (shop.index == 0)
            {
                PlaceSizedModel("KenneyFurniture/lampWall", "Left service wall lamp", c + new Vector3(-3.87f, 2.45f, 4.06f), new Vector3(0.42f, 0.57f, 0.30f), 0f, shop.building.transform);
                PlaceSizedModel("KenneyFurniture/lampWall", "Right service wall lamp", c + new Vector3(3.87f, 2.45f, 4.06f), new Vector3(0.42f, 0.57f, 0.30f), 0f, shop.building.transform);
            }
            if (shop.index == 0 || shop.index == 3)
                PlaceSizedModel("KenneyFurniture/cardboardBoxClosed", "Stored repair parts", c + new Vector3(2.25f, 0.43f, 3.0f), new Vector3(0.7f, 0.53f, 0.6f), 15f, shop.building.transform);
            PlaceSizedModel("KenneyFurniture/trashcan", "Recycling bin", c + new Vector3(-3.65f, 0.49f, 2.75f), new Vector3(0.52f, 0.62f, 0.52f), 0f, shop.building.transform);
            for (int pot = 0; pot < 2; pot++)
            {
                float x = pot == 0 ? -4.05f : 4.05f;
                PlaceSizedModel(pot == 0 ? "KenneyFurniture/plantSmall1" : "KenneyFurniture/plantSmall2", "Entry foliage", c + new Vector3(x, 0.60f, -2.55f), new Vector3(0.62f, 1.13f, 0.62f), 0f, shop.building.transform);
            }
            shop.waitingShelter = new GameObject("Expanded waiting area");
            shop.waitingShelter.transform.SetParent(shop.building.transform, false);
            for (int seat = 0; seat < 2; seat++)
            {
                float x = seat == 0 ? -3.85f : 3.85f;
                Cube("Waiting bench seat", c + new Vector3(x, 0.48f, -3.75f), new Vector3(0.72f, 0.12f, 0.8f), shop.color, shop.waitingShelter.transform);
                Cube("Waiting bench back", c + new Vector3(x, 0.87f, -4.08f), new Vector3(0.72f, 0.78f, 0.12f), Navy, shop.waitingShelter.transform);
            }
            shop.waitingShelter.SetActive(shop.state.queueLevel > 0);
            shop.lockedCover = new GameObject("Future workshop construction lot");
            Transform lot = shop.lockedCover.transform;
            Color futureWall = Color.Lerp(shop.color, Cream, 0.75f);
            Cube("Foundation", c + new Vector3(0, 0.07f, 0.9f), new Vector3(9.4f, 0.22f, 7.1f), new Color(0.75f, 0.71f, 0.63f), lot);
            Cube("Unfinished floor", c + new Vector3(0, 0.19f, 0.9f), new Vector3(9.0f, 0.05f, 6.7f), futureWall, lot);
            Cube("Back foundation beam", c + new Vector3(0, 0.39f, 4.13f), new Vector3(8.6f, 0.40f, 0.42f), trim, lot);
            for (int scaffold = 0; scaffold < 2; scaffold++)
            {
                float x = scaffold == 0 ? -3.75f : 3.75f;
                Cylinder("Scaffold post", c + new Vector3(x, 1.01f, 3.9f), new Vector3(0.09f, 0.9f, 0.09f), new Color(0.44f, 0.49f, 0.50f), lot);
                Cylinder("Safety cone", c + new Vector3(x, 0.39f, -1.9f), new Vector3(0.22f, 0.28f, 0.22f), new Color(0.96f, 0.54f, 0.26f), lot);
                Cube("Safety cone stripe", c + new Vector3(x, 0.48f, -1.9f), new Vector3(0.32f, 0.07f, 0.32f), Cream, lot);
            }
            Cube("Scaffold top beam", c + new Vector3(0, 1.9f, 3.9f), new Vector3(7.9f, 0.18f, 0.18f), new Color(0.44f, 0.49f, 0.50f), lot);
            Cube("Materials pallet", c + new Vector3(-1.9f, 0.35f, 2.9f), new Vector3(2f, 0.18f, 1.15f), new Color(0.58f, 0.39f, 0.25f), lot);
            for (int plank = 0; plank < 3; plank++)
                Cube("Stacked building material", c + new Vector3(-1.9f, 0.49f + plank * 0.13f, 2.9f), new Vector3(1.72f, 0.12f, 0.85f), futureWall, lot);
            Cylinder("Paint tin", c + new Vector3(2.1f, 0.42f, 2.6f), new Vector3(0.38f, 0.3f, 0.38f), shop.color, lot);
            Cylinder("Paint tin lid", c + new Vector3(2.1f, 0.74f, 2.6f), new Vector3(0.4f, 0.025f, 0.4f), Cream, lot);
            BuildLotFence(shop, lot);
            DressConstructionLot(c, lot, shop.index, shop.color);
            shop.lockedCover.SetActive(!shop.state.unlocked);
            shop.building.SetActive(shop.state.unlocked);
            for (int i = 0; i < shop.baseQueueLimit + MaxQueueLevel * 2; i++)
                shop.queuePoints.Add(c + new Vector3(-2.7f + (i % 3) * 1.9f, 0.15f, -3.4f - (i / 3) * 1.65f));
            for (int i = 0; i < MaxStations; i++)
            {
                StationController station = new StationController { position = c + new Vector3(-2.7f + i * 2.7f, 0f, 1.45f) };
                shop.stations.Add(station);
                CreateStation(shop, station, i);
            }
            shop.futureStationMarkers = new GameObject[MaxStations - 1];
            for (int i = 1; i < MaxStations; i++)
            {
                Vector3 p = shop.stations[i].position;
                GameObject marker = new GameObject("Future repair station " + (i + 1));
                marker.transform.SetParent(shop.building.transform);
                Cylinder("Station marker rim", p + new Vector3(0, 0.223f, 0), new Vector3(0.89f, 0.012f, 0.64f), Color.Lerp(shop.color, Cream, 0.35f), marker.transform);
                Cylinder("Station marker center", p + new Vector3(0, 0.238f, 0), new Vector3(0.77f, 0.012f, 0.52f), new Color(0.96f, 0.91f, 0.79f), marker.transform);
                PlaceSizedModel("KenneyFurniture/cardboardBoxClosed", "Future station parts", p + new Vector3(0.32f, 0.42f, 0.16f), new Vector3(0.42f, 0.34f, 0.38f), 18f, marker.transform);
                shop.futureStationMarkers[i - 1] = marker;
                marker.SetActive(i >= shop.state.stations);
            }
            shop.helperWorkers = new GameObject[MaxWorkers - MaxStations];
            shop.helpers = new HelperAgent[shop.helperWorkers.Length];
            for (int helper = 0; helper < shop.helperWorkers.Length; helper++)
            {
                Vector3 spot = c + new Vector3(helper == 0 ? 3.5f : -3.5f, 0.08f, -0.9f);
                GameObject assistant = CreatePerson("Workshop assistant", spot, shop.color, shop.building.transform, out _, out _, out _, out _);
                assistant.transform.rotation = Quaternion.Euler(0f, helper == 0 ? 225f : 135f, 0f);
                shop.helperWorkers[helper] = assistant;
                shop.helpers[helper] = new HelperAgent { body = assistant, animator = assistant.GetComponentInChildren<Animator>(), home = spot, target = spot };
            }
            BuildShopIdentity(shop);
            BuildShopInterior(shop);
            BuildRoofSign(shop);
            BuildShopDecor(shop);
            RefreshSpeedVisuals(shop);
            RefreshHelperWorkers(shop);
            BuildMasteryDetails(shop);
        }

        private static void RefreshHelperWorkers(ShopRuntime shop)
        {
            if (shop.helperWorkers == null) return;
            int unassigned = Mathf.Max(0, shop.state.workers - shop.state.stations);
            for (int helper = 0; helper < shop.helperWorkers.Length; helper++)
                shop.helperWorkers[helper].SetActive(helper < unassigned);
        }

        private void BuildMasteryDetails(ShopRuntime shop)
        {
            Vector3 c = shop.center;
            shop.masteryDetails = new GameObject[3];
            for (int i = 0; i < shop.masteryDetails.Length; i++)
            {
                GameObject stage = new GameObject("Mastery decoration " + (i + 1));
                stage.transform.SetParent(shop.building.transform, false);
                shop.masteryDetails[i] = stage;
            }
            Cube("Fresh facade band", c + new Vector3(0, 2.65f, 4.04f), new Vector3(8.8f, 0.13f, 0.14f), shop.color, shop.masteryDetails[0].transform);
            for (int side = 0; side < 2; side++)
                Sphere("Service lantern", c + new Vector3(side == 0 ? -4.0f : 4.0f, 2.8f, 3.95f), new Vector3(0.42f, 0.42f, 0.42f), new Color(1f, 0.86f, 0.44f), shop.masteryDetails[0].transform);
            Cube("Organized parts shelf", c + new Vector3(3.55f, 0.72f, 2.95f), new Vector3(1.05f, 0.10f, 0.62f), Navy, shop.masteryDetails[1].transform);
            for (int part = 0; part < 3; part++)
                Cube("Sorted replacement part", c + new Vector3(3.20f + part * 0.35f, 0.90f, 2.95f), new Vector3(0.22f, 0.26f, 0.25f), part == 1 ? shop.color : Cream, shop.masteryDetails[1].transform);
            // High mastery: a ground-level grand entrance (an overhead awning read as a table hiding the benches).
            Transform grand = shop.masteryDetails[2].transform;
            SoftCube("Premium runner edge", c + new Vector3(0f, 0.146f, -2.73f), new Vector3(1.78f, 0.012f, 0.6f), Brass, grand);
            SoftCube("Premium step runner", c + new Vector3(0f, 0.157f, -2.73f), new Vector3(1.7f, 0.03f, 0.56f), new Color(0.66f, 0.17f, 0.22f), grand);
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                // Inside the doorway: queueing customers walk from (-3.65, -3.15) to the door at (0, -2.3), passing z ≈ -2.7.
                Cylinder("Premium lantern post", c + new Vector3(sign * 1.65f, 0.64f, -2.2f), new Vector3(0.07f, 0.45f, 0.07f), Brass, grand);
                Cylinder("Premium lantern foot", c + new Vector3(sign * 1.65f, 0.22f, -2.2f), new Vector3(0.17f, 0.03f, 0.17f), Navy, grand);
                Sphere("Premium lantern globe", c + new Vector3(sign * 1.65f, 1.17f, -2.2f), new Vector3(0.26f, 0.26f, 0.26f), new Color(1f, 0.89f, 0.58f), grand);
                Cylinder("Premium topiary pot", c + new Vector3(sign * 2.3f, 0.36f, -2.2f), new Vector3(0.22f, 0.17f, 0.22f), Navy, grand);
                Sphere("Premium topiary", c + new Vector3(sign * 2.3f, 0.82f, -2.2f), new Vector3(0.6f, 0.6f, 0.6f), new Color(0.31f, 0.57f, 0.35f), grand);
            }
            UpdateMasteryDetails(shop);
            if (shop.index == 0) BuildRenovationVisuals(shop);
        }

        private void BuildRenovationVisuals(ShopRuntime shop)
        {
            Vector3 c = shop.center;
            RenovationVisualController controller = shop.building.AddComponent<RenovationVisualController>();
            GameObject starter = PlaceWorkshopArtPrefab("ApplianceLevel1", c, shop.building.transform);
            GameObject upgraded = PlaceWorkshopArtPrefab("ApplianceLevel2", c, shop.building.transform);
            PlaceWorkshopArtPrefab("ApplianceStarterDressing", Vector3.zero, starter.transform);
            controller.RegisterWorkshopInteriors(starter, upgraded);
            for (int part = 0; part < BuildingInvestment.PartCount; part++)
            for (int stage = 1; stage <= 4; stage++)
            {
                GameObject group = new GameObject(((RenovationPart)part) + " renovation stage " + stage);
                group.transform.SetParent(shop.building.transform, false);
                controller.Register((RenovationPart)part, stage, group);
                Transform parent = group.transform;
                switch ((RenovationPart)part)
                {
                    case RenovationPart.Floor:
                        if (stage == 1 || stage == 3)
                            Cube("Polished floor border", c + new Vector3(stage == 1 ? -3.75f : 3.75f, 0.218f, 0.75f), new Vector3(0.16f, 0.012f, 5.9f), Teal, parent);
                        else
                            Cube("Polished floor border", c + new Vector3(0f, 0.218f, stage == 2 ? 3.74f : -2.18f), new Vector3(7.7f, 0.012f, 0.16f), Teal, parent);
                        break;
                    case RenovationPart.Lighting:
                        if (stage <= 2)
                            PlaceSizedModel("KenneyFurniture/lampRoundFloor", "Installed corner light", c + new Vector3(stage == 1 ? -3.75f : 3.75f, 0.98f, -0.55f), new Vector3(0.42f, 1.75f, 0.42f), 0f, parent);
                        else
                        {
                            float x = stage == 3 ? -1.9f : 1.9f;
                            Cylinder("Pendant light cord", c + new Vector3(x, 2.94f, 1.15f), new Vector3(0.025f, 0.32f, 0.025f), Navy, parent);
                            Sphere("Pendant light shade", c + new Vector3(x, 2.60f, 1.15f), new Vector3(0.42f, 0.19f, 0.42f), new Color(1f, 0.85f, 0.47f), parent);
                        }
                        break;
                    case RenovationPart.Shelves:
                        float shelfX = stage <= 2 ? -3.45f : 3.45f;
                        if (stage % 2 == 1)
                            PlaceSizedModel("KenneyFurniture/bookcaseOpenLow", "New stock shelving", c + new Vector3(shelfX, 0.98f, 3.45f), new Vector3(0.74f, 1.42f, 0.55f), 0f, parent);
                        else
                            PlaceSizedModel(stage == 2 ? "KenneyFurniture/radio" : "KenneyFurniture/toaster", "Restored shelf product", c + new Vector3(shelfX, 1.72f, 3.38f), new Vector3(0.43f, 0.33f, 0.35f), 0f, parent);
                        break;
                    case RenovationPart.Workbenches:
                        float benchX = stage <= 2 ? -3.45f : 3.45f;
                        if (stage % 2 == 1)
                            PlaceSizedModel("KenneyFurniture/sideTableDrawers", "Workbench side cabinet", c + new Vector3(benchX, 0.58f, 0.55f), new Vector3(0.75f, 0.78f, 0.62f), 0f, parent);
                        else
                            PlaceSizedModel("KenneyFurniture/radio", "Workbench diagnostic tool", c + new Vector3(benchX, 1.14f, 0.55f), new Vector3(0.44f, 0.29f, 0.34f), 0f, parent);
                        break;
                    case RenovationPart.Equipment:
                        PlaceSizedModel(stage % 2 == 0 ? "KenneyFurniture/televisionVintage" : "KenneyFurniture/kitchenBlender", "New repair equipment", c + new Vector3(-2.1f + (stage - 1) * 1.38f, 1.97f, 3.56f), new Vector3(0.52f, 0.43f, 0.38f), 0f, parent);
                        break;
                    case RenovationPart.Exterior:
                        PlaceSizedModel("KenneyBuilding/column", "Restored entrance column", c + new Vector3(stage % 2 == 0 ? 3.9f : -3.9f, 1.25f, -1.45f + (stage - 1) * 0.15f), new Vector3(0.35f, 2.5f, 0.35f), 0f, parent);
                        if (stage >= 3) Cube("Restored facade trim", c + new Vector3(0, 3.44f, 4.05f + (stage - 3) * 0.22f), new Vector3(5.2f, 0.11f, 0.16f), Coral, parent);
                        break;
                }
            }
            controller.Refresh(save.applianceRenovation);
        }

        private static GameObject PlaceWorkshopArtPrefab(string name, Vector3 center, Transform parent)
        {
            GameObject prefab = Resources.Load<GameObject>("WorkshopArt/" + name);
            if (prefab == null) throw new InvalidOperationException("Missing workshop art prefab: " + name);
            GameObject instance = Instantiate(prefab, parent, false);
            instance.transform.localPosition = center;
            AdaptImportedMaterials(instance);
            return instance;
        }

        private void BuildRenovationMarkers()
        {
            Vector3 c = shops[0].center;
            Vector3[] offsets =
            {
                new Vector3(-2.0f, 0.45f, -0.8f), new Vector3(-2.9f, 2.65f, 1.4f),
                new Vector3(2.6f, 1.85f, 3.2f), new Vector3(-1.4f, 1.0f, 0.0f),
                new Vector3(1.65f, 1.0f, 2.0f), new Vector3(0f, 2.85f, 3.9f)
            };
            for (int i = 0; i < renovationMarkers.Length; i++)
            {
                renovationMarkerPoints[i] = c + offsets[i];
                GameObject marker = new GameObject("Renovation hotspot " + (RenovationPart)i);
                marker.transform.SetParent(shops[0].building.transform, false);
                Vector3 badge = renovationMarkerPoints[i];
                Cylinder("Upgrade badge gold rim", badge, new Vector3(0.29f, 0.045f, 0.29f), new Color(1f, 0.78f, 0.29f), marker.transform);
                Cylinder("Upgrade badge teal face", badge + new Vector3(0f, 0.055f, 0f), new Vector3(0.24f, 0.035f, 0.24f), Teal, marker.transform);
                Cube("Upgrade plus horizontal", badge + new Vector3(0f, 0.10f, 0f), new Vector3(0.27f, 0.022f, 0.065f), Color.white, marker.transform);
                Cube("Upgrade plus vertical", badge + new Vector3(0f, 0.10f, 0f), new Vector3(0.065f, 0.023f, 0.27f), Color.white, marker.transform);
                renovationMarkers[i] = marker;
            }
            RefreshRenovationMarkers();
        }

        private void RefreshRenovationMarkers()
        {
            int shown = 0;
            for (int i = 0; i < renovationMarkers.Length; i++)
            {
                if (renovationMarkers[i] == null) continue;
                bool eligible = UsePortraitLayout && selectedResaleStore < 0 && selectedShop == 0 && save.applianceRenovation.level < BuildingInvestment.MaxLevel && save.applianceRenovation.invested[i] < BuildingInvestment.Costs[i] && save.coins > 0;
                bool visible = eligible && shown < 2;
                renovationMarkers[i].SetActive(visible);
                if (eligible) shown++;
            }
        }

        private static void UpdateMasteryDetails(ShopRuntime shop)
        {
            if (shop.masteryDetails == null) return;
            int[] thresholds = { 1, 3, 5 };
            for (int i = 0; i < thresholds.Length; i++)
                shop.masteryDetails[i].SetActive(shop.state.masteryLevel >= thresholds[i]);
        }

        private void CreateStation(ShopRuntime shop, StationController station, int index)
        {
            GameObject stationRoot = new GameObject(shop.titleKey + " station " + (index + 1));
            stationRoot.transform.SetParent(shop.building.transform);
            Vector3 p = station.position;
            if (shop.index == 0)
            {
                PlaceWorkshopArtPrefab("ApplianceDesk", p, stationRoot.transform);
                BuildBenchDetails(shop, index, p, stationRoot.transform);
            }
            else if (shop.index == 3)
            {
                SoftCube("Bicycle service platform", p + new Vector3(0, 0.25f, 0), new Vector3(2.35f, 0.18f, 1.25f), new Color(0.30f, 0.42f, 0.42f), stationRoot.transform);
                Cylinder("Repair lift post", p + new Vector3(0, 0.60f, 0.44f), new Vector3(0.11f, 0.42f, 0.11f), Navy, stationRoot.transform);
                Cube("Repair lift clamp", p + new Vector3(0, 1.02f, 0.44f), new Vector3(0.75f, 0.12f, 0.16f), shop.color, stationRoot.transform);
                Cube("Parts trolley", p + new Vector3(0.85f, 0.48f, 0.30f), new Vector3(0.42f, 0.68f, 0.40f), new Color(0.69f, 0.45f, 0.26f), stationRoot.transform);
            }
            else
            {
                SoftCube("Bench top", p + new Vector3(0, 0.76f, 0), new Vector3(2.15f, 0.16f, 1.16f), new Color(0.64f, 0.44f, 0.29f), stationRoot.transform);
                Cube("Bench front trim", p + new Vector3(0, 0.66f, -0.55f), new Vector3(2.1f, 0.10f, 0.09f), new Color(0.83f, 0.64f, 0.39f), stationRoot.transform);
                for (int leg = 0; leg < 4; leg++)
                    Cylinder("Workbench leg", p + new Vector3(leg % 2 == 0 ? -0.83f : 0.83f, 0.38f, leg < 2 ? -0.4f : 0.4f), new Vector3(0.08f, 0.36f, 0.08f), Navy, stationRoot.transform);
                SoftCube("Bench tool drawer", p + new Vector3(0.5f, 0.52f, -0.12f), new Vector3(0.76f, 0.24f, 0.7f), new Color(0.38f, 0.46f, 0.50f), stationRoot.transform);
                Sphere("Drawer knob", p + new Vector3(0.5f, 0.52f, -0.49f), new Vector3(0.07f, 0.07f, 0.07f), Cream, stationRoot.transform);
                BuildBenchDetails(shop, index, p, stationRoot.transform);
            }
            if (shop.index != 0)
            {
                Cylinder("Desk lamp base", p + new Vector3(-0.73f, 0.90f, 0.23f), new Vector3(0.15f, 0.035f, 0.15f), Navy, stationRoot.transform);
                Cylinder("Desk lamp arm", p + new Vector3(-0.73f, 1.12f, 0.23f), new Vector3(0.035f, 0.22f, 0.035f), Navy, stationRoot.transform);
                Sphere("Desk lamp shade", p + new Vector3(-0.73f, 1.32f, 0.23f), new Vector3(0.34f, 0.20f, 0.34f), new Color(0.97f, 0.80f, 0.44f), stationRoot.transform);
            }
            station.itemAnchor = new GameObject("Repair item anchor").transform;
            station.itemAnchor.SetParent(stationRoot.transform, false);
            station.itemAnchor.position = p + new Vector3(0, 1.04f, 0);
            station.anchorRest = station.itemAnchor.localPosition;
            station.progressTrack = new GameObject("Repair progress");
            station.progressTrack.transform.SetParent(stationRoot.transform, false);
            Cube("Progress frame", p + new Vector3(0, 1.56f, 0.02f), new Vector3(1.6f, 0.24f, 0.1f), Cream, station.progressTrack.transform);
            Cube("Progress background", p + new Vector3(0, 1.56f, 0), new Vector3(1.45f, 0.13f, 0.13f), Navy, station.progressTrack.transform);
            station.progressFill = Cube("Progress fill", p + new Vector3(-0.65f, 1.56f, -0.02f), new Vector3(0.08f, 0.09f, 0.16f), Teal, station.progressTrack.transform).transform;
            station.progressTrack.SetActive(false);
            station.repairEffect = new GameObject("Visible repair sparks");
            station.repairEffect.transform.SetParent(stationRoot.transform);
            station.repairEffect.transform.position = p + new Vector3(0, 1.12f, 0);
            Vector3[] sparks = { new Vector3(-0.42f, 0.07f, 0), new Vector3(0.42f, 0.13f, 0), new Vector3(0, 0.26f, -0.34f), new Vector3(0, 0.05f, 0.34f) };
            station.repairSparks = new Renderer[sparks.Length];
            for (int spark = 0; spark < sparks.Length; spark++)
                station.repairSparks[spark] = Sphere("Repair spark " + spark, station.repairEffect.transform.position + sparks[spark], new Vector3(0.14f, 0.14f, 0.14f), new Color(1f, 0.73f, 0.25f), station.repairEffect.transform).GetComponent<Renderer>();
            station.repairEffect.SetActive(false);
            station.coinBurst = new GameObject[7];
            for (int coin = 0; coin < station.coinBurst.Length; coin++)
            {
                station.coinBurst[coin] = Sphere("Earned gold " + coin, p + new Vector3(0, 1.3f, 0), new Vector3(0.18f, 0.045f, 0.18f), new Color(1f, 0.75f, 0.16f), stationRoot.transform);
                station.coinBurst[coin].SetActive(false);
            }
            BuildSpeedKit(shop, station, stationRoot.transform);
            GameObject worker = CreatePerson("Repair worker", p + new Vector3(0, 0.08f, 1.35f), shop.color, stationRoot.transform, out Transform leftArm, out _, out _, out _, shop.index * MaxStations + index);
            worker.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            station.workerArm = leftArm;
            station.workerAnimator = worker.GetComponentInChildren<Animator>();
            station.workerBody = worker;
            worker.SetActive(index < shop.state.workers);
            stationRoot.SetActive(index < shop.state.stations);
        }

        private void Spawn(ShopRuntime shop)
        {
            if (!CustomerQueuePolicy.CanAccept(customers.Count, MaxCustomers, shop.queue.Count, shop.queueLimit, shop.queuePoints.Count))
            {
                shop.lostCustomers++;
                CountShiftLoss();
                if (selectedShop == shop.index && Time.time - shop.lastQueueNotice >= 45f)
                {
                    Notice(T("queueFullHint"));
                    shop.lastQueueNotice = Time.time;
                }
                RequestRefresh();
                return;
            }
            Vector3 start = ShopEntrance(shop);
            CustomerBody person = TakeCustomerBody(start);
            ItemKind itemKind = MaybeTelevision(shop.index, PickItem(shop.index));
            PooledItem item = TakeItem(itemKind, person.root.transform);
            CustomerAgent customer = new CustomerAgent { baseScale=person.baseScale, body=person.root, carriedItem=item.root, itemStatus=item.status, itemKind=itemKind, reward=CityRules.ScaleReward(RewardForShop(shop) + ItemBonus(itemKind), save.cityIndex), repairSeconds=RepairSecondsForItem(shop, itemKind), leftArm=person.leftArm, rightArm=person.rightArm, leftLeg=person.leftLeg, rightLeg=person.rightLeg, animator=person.animator, shop=shop, phase=CustomerPhase.Arriving };
            customerBodies[customer] = person;
            if (selectedShop == shop.index && cameraController.ZoomedIn && !AnyPanelOpen()) PlaySound(arrivalSound);
            customers.Add(customer);
            shop.queue.Enqueue(customer);
            RouteToQueue(customer, shop.queuePoints[shop.queue.Count - 1]);
            RequestRefresh();
        }

        // Customers and their items are reused instead of instantiated and destroyed for every visit.
        private sealed class CustomerBody
        {
            public GameObject root;
            public Transform leftArm, rightArm, leftLeg, rightLeg;
            public Animator animator;
            public Vector3 baseScale;
        }

        private sealed class PooledItem
        {
            public Transform root;
            public Renderer status;
        }

        private CustomerBody TakeCustomerBody(Vector3 start)
        {
            if (customerBodyPool.Count > 0)
            {
                CustomerBody reused = customerBodyPool.Pop();
                reused.root.transform.SetPositionAndRotation(start, Quaternion.identity);
                reused.root.transform.localScale = reused.baseScale;
                reused.leftArm.localRotation = Quaternion.identity;
                reused.rightArm.localRotation = Quaternion.identity;
                reused.leftLeg.localRotation = Quaternion.identity;
                reused.rightLeg.localRotation = Quaternion.identity;
                reused.root.SetActive(true);
                EmoteBubble.Hide(reused.root);
                SetCrown(reused.root, false);
                if (reused.animator != null) reused.animator.Play("Idle", 0, 0f);
                return reused;
            }
            Color shirt = UnityEngine.Random.value > 0.5f ? new Color(0.51f, 0.54f, 0.83f) : new Color(0.95f, 0.68f, 0.31f);
            GameObject person = CreatePerson("Customer", start, shirt, null, out Transform leftArm, out Transform rightArm, out Transform leftLeg, out Transform rightLeg);
            CustomerBody created = new CustomerBody { root = person, leftArm = leftArm, rightArm = rightArm, leftLeg = leftLeg, rightLeg = rightLeg, animator = person.GetComponentInChildren<Animator>(), baseScale = person.transform.localScale };
            return created;
        }

        private PooledItem TakeItem(ItemKind kind, Transform carrier)
        {
            if (itemPool.TryGetValue(kind, out Stack<PooledItem> pool) && pool.Count > 0)
            {
                PooledItem reused = pool.Pop();
                reused.root.SetParent(carrier, false);
                HoldItem(reused.root, kind);
                SetItemScreen(reused.root, false);
                reused.status.sharedMaterial = MaterialFor(new Color(0.94f, 0.33f, 0.27f));
                SetBrokenSmoke(reused.root, true);
                reused.root.gameObject.SetActive(true);
                return reused;
            }
            GameObject created = CreateItem(kind, carrier, out Renderer status);
            HoldItem(created.transform, kind);
            return new PooledItem { root = created.transform, status = status };
        }

        private static float HeldItemScale(ItemKind kind)
        {
            return kind == ItemKind.Phone || kind == ItemKind.PhonePro || kind == ItemKind.Tablet || kind == ItemKind.Smartwatch ? 0.4f : 1f;
        }

        private void RecycleCustomer(CustomerAgent customer)
        {
            if (!customerBodies.TryGetValue(customer, out CustomerBody body))
            {
                Destroy(customer.body);
                return;
            }
            customerBodies.Remove(customer);
            if (!itemPool.TryGetValue(customer.itemKind, out Stack<PooledItem> pool))
            {
                pool = new Stack<PooledItem>();
                itemPool.Add(customer.itemKind, pool);
            }
            if (poolRoot == null) poolRoot = new GameObject("Customer item pool").transform;
            customer.carriedItem.gameObject.SetActive(false);
            customer.carriedItem.SetParent(poolRoot, false);
            pool.Push(new PooledItem { root = customer.carriedItem, status = customer.itemStatus });
            body.root.SetActive(false);
            customerBodyPool.Push(body);
        }

        private void AssignStations(ShopRuntime shop)
        {
            bool changed = false;
            for (int i = 0; i < Mathf.Min(shop.state.stations, shop.state.workers) && shop.queue.Count > 0; i++)
            {
                StationController station = shop.stations[i];
                if (station.customer != null) continue;
                CustomerAgent candidate = NextCustomerForStation(shop);
                if (candidate == null || !station.TryAssign(candidate)) continue;
                RemoveQueueReservation(shop, candidate);
                changed = true;
            }
            if (changed) RequestRefresh();
        }

        private static CustomerAgent NextCustomerForStation(ShopRuntime shop)
        {
            CustomerAgent first = null;
            foreach (CustomerAgent waiting in shop.queue)
            {
                if (waiting.phase != CustomerPhase.Queued || !waiting.reservedQueuePoint.HasValue
                    || Flat(waiting.body.transform.position, waiting.reservedQueuePoint.Value) > 0.6f) continue;
                if (waiting.vip || waiting.urgentSaved) return waiting;
                if (first == null) first = waiting;
            }
            return first;
        }

        private static void RemoveQueueReservation(ShopRuntime shop, CustomerAgent leaving)
        {
            int count = shop.queue.Count;
            int slot = 0;
            for (int i = 0; i < count; i++)
            {
                CustomerAgent waiting = shop.queue.Dequeue();
                if (waiting == leaving) continue;
                shop.queue.Enqueue(waiting);
                RouteToQueue(waiting, shop.queuePoints[slot++]);
            }
        }

        private void UpdateStations(ShopRuntime shop, float dt)
        {
            for (int i = 0; i < shop.state.stations; i++)
            {
                StationController station = shop.stations[i];
                station.UpdateVisuals(dt, out bool repairing, out bool successVisible);
                if (repairing) repairEffectFrames++;
                else if (successVisible) successEffectFrames++;
                if (station == stalledStation && Time.time < stallExpires) continue;
                if (repairing && ManagerHired(shop.index) && !station.activeBoosted && !(TutorialRepairReady && shop.index == 0))
                {
                    station.activeBoosted = true;
                    station.activePromptShown = true;
                    station.followUpTapped = true;
                }
                if (TutorialRepairReady && shop.index == 0 && repairing && !station.activeBoosted && station.remaining <= station.total * 0.5f) continue;
                if (!station.AdvanceRepair(dt * BenchFactor(shop, i) * (Time.time < queueRushUntil[shop.index] ? 2.5f : 1f) * (station.activeBoosted ? 2f : 1f))) continue;
                CustomerAgent customer = station.customer;
                if (customer.TryMarkPaid())
                {
                    long reward = (long)Math.Round(customer.reward * CampaignRules.IncomeMultiplier(save, DateTime.UtcNow) * NightShiftRules.IncomeFactor(customer.shop.state.nightShift, currentDaylight));
                    if (shop.index == 0 && ShiftRushActive) reward += Math.Max(1L, reward * 3 / 10);
                    if (shop.index == 0 && ShiftRunning && save.shiftChoice == 1) reward += Math.Max(1L, reward / 5);
                    if (station.activeTip) reward += Math.Max(1L, (long)Math.Round(reward * (10 + 10 * station.activeTipTier) / 100.0));
                    // Into the shop's till (or straight to the player when a manager runs the shop).
                    reward = PayIntoShop(shop, reward, station.position);
                    if (customer.vip && UnityEngine.Random.value < 0.35f) { save.diamonds++; Notice(T("vipDiamond")); }
                    if (customer.urgentSaved && UrgentRules.DiamondTip(UnityEngine.Random.value))
                    {
                        save.diamonds++;
                        Notice(save.language == "tr" ? "Acil tamir bahşişi: +1 elmas" : "Urgent repair tip: +1 diamond");
                    }
                    if (customer.lucky)
                    {
                        AddChest(BoxRules.Iron, quiet: true);
                        Notice(save.language == "tr" ? "Şans müşterisi nadir parça bıraktı. Demir sandık kazandın!"
                            : "A lucky customer left a rare part. You earned an iron chest!");
                    }
                    completedJobIncome += reward;
                    PlaySound(rewardSound);
                    completedJobs++;
                    if (queueSoakMode)
                    {
                        queueSoakLongestGap = Mathf.Max(queueSoakLongestGap, queueSoakElapsed - queueSoakLastRepair);
                        queueSoakLastRepair = queueSoakElapsed;
                    }
                    CountShiftRepair(customer.vip, station.activeTip);
                    completedByKind[(int)customer.itemKind]++;
                    if (shop.index == 0) save.applianceJobs++;
                    else if (shop.index == 1) save.phoneJobs++;
                    else if (shop.index == 2) save.computerJobs++;
                    else save.bicycleJobs++;
                    if (reward > 0 && rewardPopups != null) rewardPopups.Show(station.position + new Vector3(0f, 2.1f, 0f), "+" + reward);
                    if (reward > 0 && (ManagerHired(shop.index) || shop.index == 0 && save.applianceJobs == 1)) FlyCoins(station.position + new Vector3(0f, 1.4f, 0f));
                    EmoteBubble.Show(customer.body, UnityEngine.Random.value < 0.3f ? "emote_heart" : "emote_faceHappy", 1.6f);
                    CheckMissions();
                    MarkSaveDirty();
                    RequestRefresh();
                }
                customer.CompleteRepair();
                station.FinishRepair(customer);
                OnBenchRepairDone(shop, i);
            }
        }

        private void UpdateCustomers(float dt)
        {
            for (int i = customers.Count - 1; i >= 0; i--)
            {
                CustomerAgent customer = customers[i];
                if (customer.phase == CustomerPhase.Queued)
                {
                    // Nobody walks out while the player is still reading the opening screens.
                    if (!OnboardingPause) customer.queuedSeconds += dt;
                    if (customer.queuedSeconds >= PatienceSeconds(customer.shop))
                    {
                        RemoveQueueReservation(customer.shop, customer);
                        customer.shop.lostCustomers++;
                        CountShiftLoss();
                        customer.phase = CustomerPhase.Leaving;
                        RouteOut(customer);
                        EmoteBubble.Show(customer.body, "urgent_angry", 1.5f);
                        RequestRefresh();
                    }
                    else if (!customer.waitEmoteShown && customer.queuedSeconds > 10f)
                    {
                        customer.waitEmoteShown = true;
                        EmoteBubble.Show(customer.body, "emote_dots3", 2.4f);
                    }
                }
                // Giving way must never become a standoff: after a short wait the customer walks on regardless.
                bool crowded = CustomerMustYieldAtWaypoint(customer, i);
                customer.yieldedSeconds = crowded ? customer.yieldedSeconds + dt : 0f;
                bool yield = crowded && customer.yieldedSeconds < MaxYieldSeconds;
                if (!customer.Tick(dt, save, RepairTurboFactor() * (customer.shop.index == 0 && ShiftRunning && save.shiftChoice == 2 ? 1.2f : 1f), yield))
                {
                    if (!CustomerStuck(customer, dt)) continue;
                    // A walker that has not moved for a long time would hold a queue slot or the
                    // 30-customer cap forever and stop every shop; finish its walk instead.
                    stuckCustomerRecoveries++;
                    if (stuckCustomerRecoveries <= 20)
                        Debug.LogWarning("[Queue] Stuck customer recovered: shop=" + customer.shop.index + " phase=" + customer.phase
                            + " pos=" + customer.body.transform.position.ToString("F2") + " target=" + customer.target.ToString("F2")
                            + " route=" + customer.RouteCount + " yielded=" + customer.yieldedSeconds.ToString("F1") + " active=" + customer.body.activeInHierarchy);
                    if (customer.phase != CustomerPhase.Leaving) { customer.SnapToRouteEnd(); continue; }
                }
                RecycleCustomer(customer);
                customers.RemoveAt(i);
            }
        }

        private const float StuckCustomerSeconds = 8f;
        private const float UnknotSeconds = 2.5f;
        private int stuckCustomerRecoveries;

        // Walking customers always move unless they briefly give way (at most MaxYieldSeconds).
        private static bool CustomerStuck(CustomerAgent customer, float dt)
        {
            if (customer.phase == CustomerPhase.Queued || customer.phase == CustomerPhase.Repairing || customer.body == null)
            {
                customer.stuckSeconds = 0f;
                if (customer.body != null) customer.progressPoint = customer.body.transform.position;
                return false;
            }
            if (Flat(customer.body.transform.position, customer.progressPoint) > 0.3f)
            {
                customer.progressPoint = customer.body.transform.position;
                customer.stuckSeconds = 0f;
                return false;
            }
            customer.stuckSeconds += dt;
            // First remedy: stop pushing this walker around for a few seconds so it simply walks on.
            if (customer.stuckSeconds >= UnknotSeconds && !customer.Ghost) customer.ghostUntil = Time.time + 4f;
            return customer.stuckSeconds >= StuckCustomerSeconds;
        }

        private bool CustomerMustYieldAtWaypoint(CustomerAgent customer, int index)
        {
            if (customer.phase == CustomerPhase.Repairing) return false;
            float mine = Flat(customer.body.transform.position, customer.target);
            for (int i = 0; i < customers.Count; i++)
            {
                if (i == index) continue;
                CustomerAgent other = customers[i];
                // Customers standing in the queue or at a bench are not traffic; waiting for them would block the door.
                if (other.shop != customer.shop || other.phase == CustomerPhase.Repairing || other.phase == CustomerPhase.Queued || !other.body.activeSelf) continue;
                if (Flat(other.target, customer.target) > 0.15f) continue;
                float theirs = Flat(other.body.transform.position, other.target);
                if (theirs > 2f) continue;
                if (theirs < mine - 0.02f || (Mathf.Abs(theirs - mine) <= 0.02f && i < index)) return true;
            }
            return false;
        }
        private void AddStation()
        {
            ShopRuntime shop = shops[selectedShop];
            ShopController.Result result = ShopController.AddStation(save, shop.state, shop.stationCosts, MaxStations);
            if (result == ShopController.Result.LimitReached) { UpgradeMastery(shop); return; }
            if (!ShopPurchaseSucceeded(result)) return;
            CompleteStationPurchase(shop);
        }

        private void CompleteStationPurchase(ShopRuntime shop)
        {
            if (shop.index == 0 && save.firstBenchPlaySeconds < 0) save.firstBenchPlaySeconds = save.playSeconds;
            PlaySound(purchaseSound);
            shop.building.transform.Find(shop.titleKey + " station " + shop.state.stations).gameObject.SetActive(true);
            if (shop.futureStationMarkers != null) shop.futureStationMarkers[shop.state.stations - 2].SetActive(false);
            shop.stations[shop.state.stations - 1].workerBody.SetActive(shop.state.workers >= shop.state.stations);
            RefreshHelperWorkers(shop);
            if (!smokeMode && !renderMode)
            {
                Vector3 position = shop.stations[shop.state.stations - 1].position;
                Puff(shop.index, position + Vector3.up * 0.5f);
                StartCoroutine(StationBuildPop(shop, shop.state.stations));
                if (cameraController.ZoomedIn) cameraController.FocusOn(shop.center);
                if (CheckMissions() == 0)
                {
                    PlaySound(milestoneSound);
                    Celebrate();
                }
            }
            else CheckMissions();
            Save(); RefreshAll();
        }

        private void OpenInvestmentPanel()
        {
            if (selectedShop != 0 || selectedResaleStore >= 0) return;
            goalsPanel.SetActive(false);
            upgradesPanel.SetActive(false);
            workerPanel.SetActive(false);
            investmentPanel.SetActive(true);
            RefreshAll();
        }

        private void SelectRenovationPart(RenovationPart part)
        {
            selectedRenovationPart = part;
            RefreshAll();
        }

        private void ContributeRenovation(long amount)
        {
            if (selectedShop != 0) return;
            if (!BuildingInvestment.TryContribute(save, selectedRenovationPart, amount, out long charged, out bool levelCompleted)) return;
            shops[0].building.GetComponent<RenovationVisualController>().Refresh(save.applianceRenovation);
            PlaySound(purchaseSound);
            if (BuildingInvestment.IsBuilding(save.applianceRenovation))
            {
                constructionCrew.SetActive(true);
                Notice(T("constructionStarted"));
            }
            Save(); RefreshAll();
        }

        private void HireWorker()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!ShopPurchaseSucceeded(ShopController.HireWorker(save, shop.state, shop.index, MaxWorkers, DateTime.UtcNow))) return;
            if (shop.state.workers <= shop.state.stations)
                shop.stations[shop.state.workers - 1].workerBody.SetActive(true);
            RefreshHelperWorkers(shop);
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void HireWorkerWithCoins()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!ShopPurchaseSucceeded(ShopController.HireWorkerWithCoins(save, shop.state, shop.stationCosts, shop.index, MaxWorkers, DateTime.UtcNow))) return;
            if (shop.state.workers <= shop.state.stations)
                shop.stations[shop.state.workers - 1].workerBody.SetActive(true);
            RefreshHelperWorkers(shop);
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private static long MasteryCost(ShopRuntime shop)
        {
            return ShopController.MasteryCost(shop.index, shop.state.masteryLevel);
        }

        private long RewardForShop(ShopRuntime shop)
        {
            long baseReward = shop.reward + EconomyRules.MasteryRewardBonus(shop.index, shop.state.masteryLevel);
            long reward = shop.index == 0 ? (long)Math.Round(baseReward * BuildingInvestment.RevenueFactor(save.applianceRenovation)) : baseReward;
            return (long)Math.Round(reward * DecorRules.IncomeFactor(shop.state.decorLevel) * CityRules.ShopRewardFactor(save.cityIndex, shop.index));
        }

        private static int ItemBonus(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Blender: return 2;
                case ItemKind.Tablet: return 6;
                case ItemKind.Smartwatch: return 4;
                case ItemKind.GameConsole: return 8;
                case ItemKind.Speaker: return 3;
                case ItemKind.Vacuum: return 7;
                case ItemKind.Scooter: return 6;
                case ItemKind.Radio: return 3;
                case ItemKind.Microwave: return 5;
                case ItemKind.Washer: return 14;
                case ItemKind.FridgeSmall: return 18;
                case ItemKind.FridgeLarge: return 26;
                case ItemKind.TelevisionAntenna: return 12;
                case ItemKind.TelevisionModern: return 18;
                case ItemKind.TelevisionVintage: return 22;
                case ItemKind.PhonePro: return 12;
                case ItemKind.Monitor: return 20;
                case ItemKind.BicycleCity: return 15;
                case ItemKind.BicycleSport: return 30;
                default: return 0;
            }
        }

        // Each shop sees a spread of jobs; the rarer, bigger ones pay more and take longer.
        private static ItemKind PickItem(int shopIndex)
        {
            float roll = UnityEngine.Random.value;
            switch (shopIndex)
            {
                case 1: return roll < 0.45f ? ItemKind.Phone : roll < 0.70f ? ItemKind.PhonePro : roll < 0.90f ? ItemKind.Tablet : ItemKind.Smartwatch;
                case 2: return roll < 0.45f ? ItemKind.Laptop : roll < 0.70f ? ItemKind.Monitor : roll < 0.88f ? ItemKind.GameConsole : ItemKind.Speaker;
                case 3: return roll < 0.45f ? ItemKind.BicycleCity : roll < 0.80f ? ItemKind.BicycleSport : ItemKind.Scooter;
                default: return ApplianceItems[UnityEngine.Random.Range(0, ApplianceItems.Length)];
            }
        }

        private static float ItemTimeMultiplier(ItemKind kind)
        {
            return 1f + ItemBonus(kind) / 25f;
        }

        private void UpgradeMastery(ShopRuntime shop)
        {
            if (ShopUnderConstruction(shop.index)) { Notice(CT("closedWhileBuilding")); return; }
            if (!ShopPurchaseSucceeded(ShopController.UpgradeMastery(save, shop.state, shop.index))) return;
            UpdateMasteryDetails(shop);
            StartConstruction(shop.index, BuildRules.LevelUp, BuildRules.LevelUpSeconds(shop.state.masteryLevel + 1));
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void UpgradeSpeed()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!ShopPurchaseSucceeded(ShopController.UpgradeSpeed(save, shop.state, shop.speedCosts))) return;
            RefreshSpeedVisuals(shop);
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void UpgradeQueue()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!ShopPurchaseSucceeded(ShopController.UpgradeQueue(save, shop.state, shop.queueCosts, MaxQueueLevel))) return;
            shop.queueLimit = shop.baseQueueLimit + shop.state.queueLevel * 2;
            if (shop.waitingShelter != null) shop.waitingShelter.SetActive(true);
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void UpgradeWorker()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!ShopPurchaseSucceeded(ShopController.TrainWorker(save, shop.state, selectedWorker, MaxStations, true))) return;
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void TrainWorkerWithCoins()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!ShopPurchaseSucceeded(ShopController.TrainWorker(save, shop.state, selectedWorker, MaxStations, false))) return;
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void CloseWorkerPanel() { workerPanel.SetActive(false); }

        private void UnlockNextShop()
        {
            if (save.bicycles.unlocked) { ToggleCityPanel(); return; }
            int next = !save.phones.unlocked ? 1 : !save.computers.unlocked ? 2 : 3;
            if (shops[next].state.unlocked) { SelectShop(next); return; }
            if (!ShopPurchaseSucceeded(ShopController.Unlock(save, shops[next - 1].state, shops[next].state, ShopUnlockPrice(shops[next])))) return;
            PlaySound(purchaseSound);
            Celebrate();
            SelectShop(next);
            StartConstruction(next, BuildRules.Opening, BuildRules.OpeningSeconds(next));
            int missionReward = CheckMissions();
            Save();
            if (missionReward == 0) Notice(T("shopOpened"));
        }

        private bool ShopPurchaseSucceeded(ShopController.Result result)
        {
            if (result == ShopController.Result.Success)
            {
                if (upgradesPanel != null && upgradesPanel.activeSelf) upgradePurchasesWhileOpen++;
                return true;
            }
            if (result == ShopController.Result.NotEnoughCoins) Notice(T("notEnough"));
            else if (result == ShopController.Result.NotEnoughDiamonds) { Notice(T("notEnoughDiamonds")); if (PurchaseService.Ready) OpenStore(); }
            else if (result == ShopController.Result.NeedsPreviousStation) Notice(T("needStation"));
            return false;
        }

        private bool Spend(long amount)
        {
            if (save.coins < amount) { Notice(T("notEnough")); return false; }
            save.coins -= amount;
            return true;
        }

        private void SwitchLanguage()
        {
            save.language = save.language == "tr" ? "en" : "tr";
            Save(); RefreshAll();
        }

        private void SetLanguage(string language)
        {
            if (language != "tr" && language != "en") return;
            save.language = language;
            Save(); RefreshAll();
        }

        private void OpenWorkers()
        {
            if (!shops[selectedShop].state.unlocked) return;
            selectedWorker = 0;
            workerPanel.SetActive(true);
            RefreshAll();
        }

        private void ToggleSettings()
        {
            bool opening = !settingsPanel.activeSelf;
            if (goalsPanel != null) goalsPanel.SetActive(false);
            if (profilePanel != null) profilePanel.SetActive(false);
            settingsPanel.transform.GetChild(0).gameObject.SetActive(true);
            if (opening && upgradesPanel != null) upgradesPanel.SetActive(false);
            if (opening && workerPanel != null) workerPanel.SetActive(false);
            if (opening && rewardsPanel != null) rewardsPanel.SetActive(false);
            if (opening && cityPanel != null) cityPanel.SetActive(false);
            if (!opening) CommitNames();
            settingsPanel.SetActive(opening);
            if (opening)
            {
                cityInput.text = string.IsNullOrEmpty(save.cityName) ? T("title") : save.cityName;
                nicknameInput.text = string.IsNullOrEmpty(save.nickname) ? T("defaultPlayer") : save.nickname;
                cityInput.ForceLabelUpdate();
                nicknameInput.ForceLabelUpdate();
            }
            if (opening) { timeScaleBeforeSettings = Time.timeScale; Time.timeScale = 0f; }
            else Time.timeScale = timeScaleBeforeSettings;
            RefreshAll();
        }

        private void ToggleProfile()
        {
            bool opening = !profilePanel.activeSelf;
            if (opening && settingsPanel.activeSelf) CommitNames();
            settingsPanel.transform.GetChild(0).gameObject.SetActive(!opening);
            profilePanel.SetActive(opening);
            RefreshAll();
        }

        private void ToggleRewards()
        {
            bool opening = !rewardsPanel.activeSelf;
            if (goalsPanel != null) goalsPanel.SetActive(false);
            if (opening && upgradesPanel != null) upgradesPanel.SetActive(false);
            if (opening && workerPanel != null) workerPanel.SetActive(false);
            if (opening && cityPanel != null) cityPanel.SetActive(false);
            rewardsPanel.SetActive(opening);
            RefreshAll();
        }

        private void ToggleGoalsPanel()
        {
            bool opening = !goalsPanel.activeSelf;
            if (opening)
            {
                upgradesPanel.SetActive(false);
                workerPanel.SetActive(false);
                rewardsPanel.SetActive(false);
                cityPanel.SetActive(false);
                investmentPanel.SetActive(false);
            }
            goalsPanel.SetActive(opening);
            RefreshAll();
        }

        private void ClaimDailyMission(int index)
        {
            DailyMissions.EnsureCurrent(save, DateTime.UtcNow);
            if (!DailyMissions.TryClaim(save, index, out bool allClaimed)) return;
            PlaySound(rewardSound);
            Notice(allClaimed ? T("dailyAllClaimed") : T("dailyClaimedNotice"));
            if (allClaimed) AddChest(BoxRules.Iron);
            Save(); RefreshAll();
        }

        private static long ResaleIncome(ResaleStoreSave store, int baseIncome)
        {
            return store.unlocked ? baseIncome * (1L + store.shelves + store.storage + store.sales) : 0L;
        }

        private void UpgradeResaleStore(int index)
        {
            ResaleStoreSave store = index == 0 ? save.city.electronics : save.city.furnishings;
            int unlockCost = index == 0 ? 750 : 1400;
            bool justOpened = !store.unlocked;
            if (!store.unlocked)
            {
                if (!save.computers.unlocked || !Spend(unlockCost)) return;
                store.unlocked = true;
            }
            else if (store.shelves < 3)
            {
                if (!Spend(180L * (store.shelves + 1) * (index + 1))) return;
                store.shelves++;
            }
            else if (store.storage < 3)
            {
                if (!Spend(220L * (store.storage + 1) * (index + 1))) return;
                store.storage++;
            }
            else if (store.sales < 3)
            {
                if (!Spend(260L * (store.sales + 1) * (index + 1))) return;
                store.sales++;
            }
            else return;
            RefreshResaleStoreVisual(index);
            if (justOpened) { cityPanel.SetActive(false); FocusResaleStore(index); }
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void ClaimCityFinalContract()
        {
            if (save.city.finalContractClaimed) return;
            if (save.mission < MissionRewards.Length || TotalSavedJobs() < 120 ||
                !save.city.electronics.unlocked || !save.city.furnishings.unlocked) return;
            save.city.finalContractClaimed = true;
            PlayerProfileStats.CreditCoins(save, 1200);
            save.diamonds += 5;
            PlaySound(rewardSound);
            Save(); RefreshAll();
        }

        private void ToggleCityPanel()
        {
            bool opening = !cityPanel.activeSelf;
            if (goalsPanel != null) goalsPanel.SetActive(false);
            if (opening)
            {
                upgradesPanel.SetActive(false);
                workerPanel.SetActive(false);
                rewardsPanel.SetActive(false);
                if (settingsPanel.activeSelf) ToggleSettings();
            }
            cityPanel.SetActive(opening);
            RefreshAll();
        }

        private static string SanitizeName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            List<char> characters = new List<char>();
            foreach (char letter in value.Trim())
            {
                if (char.IsControl(letter)) continue;
                characters.Add(letter);
                if (characters.Count == 18) break;
            }
            return new string(characters.ToArray()).Trim();
        }

        private void CommitNames()
        {
            save.cityName = SanitizeName(cityInput.text);
            save.nickname = SanitizeName(nicknameInput.text);
            Save(); RefreshAll();
        }

        private void ToggleHaptics()
        {
            save.hapticsOff = !save.hapticsOff;
            Haptics.Enabled = !save.hapticsOff;
            Haptics.Purchase();
            Save(); RefreshAll();
        }

        private void ToggleSound()
        {
            save.soundEnabled = !save.soundEnabled;
            if (save.soundEnabled) PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void ToggleUpgrades()
        {
            // "Manage" on a selected store opens that store's own card, not the whole city list.
            if (selectedResaleStore >= 0) { OpenResalePanel(selectedResaleStore); return; }
            if (upgradesPanel == null) return;
            if (workerPanel != null) workerPanel.SetActive(false);
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            if (cityPanel != null) cityPanel.SetActive(false);
            bool closing = upgradesPanel.activeSelf;
            upgradesPanel.SetActive(!closing);
            if (!closing) upgradePurchasesWhileOpen = 0;
            RefreshAll();
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip != null && clip == purchaseSound && !smokeMode) Haptics.Purchase();
            if (!EffectsOn || smokeMode || clip == null || soundSource == null) return;
            if (!soundscapePaused) soundSource.PlayOneShot(clip, 0.25f * Mathf.Clamp01(save.effectsVolume));
        }

        private static AudioClip CreateTone(string name, float startHz, float endHz, float seconds)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * seconds);
            float[] samples = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                phase += 2f * Mathf.PI * Mathf.Lerp(startHz, endHz, t) / sampleRate;
                samples[i] = Mathf.Sin(phase) * (1f - t) * Mathf.Min(1f, t * 18f) * 0.4f;
            }
            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void BuildInterface()
        {
            GameObject canvasObject = new GameObject("Game UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            GameObject safeObject = new GameObject("Safe UI", typeof(RectTransform));
            safeRoot = safeObject.GetComponent<RectTransform>();
            safeRoot.SetParent(canvas.transform, false);
            safeRoot.anchorMin = Vector2.zero;
            safeRoot.anchorMax = Vector2.one;
            safeRoot.offsetMin = Vector2.zero;
            safeRoot.offsetMax = Vector2.zero;
            UpdateSafeArea();
            GameObject eventSystem = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
            eventSystem.transform.SetParent(canvasObject.transform);
            BuildLotBubbles();
            GameObject titlePill = Panel("Game title pill", new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -10), new Vector2(290, 62), new Color(0.10f, 0.18f, 0.25f, 0.94f));
            titlePill.GetComponent<Image>().raycastTarget = false;
            Label("title", "Repair Town", new Vector2(27, -13), new Vector2(265, 55), 27, TextAnchor.MiddleLeft, Color.white);
            GameObject playerPill = Panel("Player name pill", new Vector2(0, 1), new Vector2(0, 1), new Vector2(310, -10), new Vector2(245, 62), new Color(0.10f, 0.18f, 0.25f, 0.84f));
            playerPill.GetComponent<Image>().raycastTarget = false;
            playerText = Label("player", "", new Vector2(320, -13), new Vector2(225, 55), 24, TextAnchor.MiddleCenter, Color.white);
            GameObject coinPill = Panel("Coin pill", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-468, -10), new Vector2(205, 62), new Color(0.10f, 0.18f, 0.25f, 0.94f));
            RectTransform coinRect = coinPill.GetComponent<RectTransform>();
            coinRect.pivot = new Vector2(0f, 1f);
            coinPill.GetComponent<Image>().raycastTarget = false;
            coinText = Label("coins", "", new Vector2(-458, -13), new Vector2(185, 55), 27, TextAnchor.MiddleCenter, new Color(1f, 0.87f, 0.42f), true);
            GameObject diamondPill = Panel("Diamond pill", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-675, -10), new Vector2(190, 62), new Color(0.10f, 0.18f, 0.25f, 0.94f));
            diamondPill.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            diamondPill.GetComponent<Image>().raycastTarget = false;
            diamondText = Label("diamonds", "", new Vector2(-665, -13), new Vector2(170, 55), 25, TextAnchor.MiddleCenter, new Color(0.51f, 0.89f, 1f), true);
            MakeButton("settings", "", new Vector2(-247, -13), new Vector2(105, 56), ToggleSettings, true, new Color(0.25f, 0.39f, 0.48f));
            MakeButton("language", "EN / TR", new Vector2(-127, -13), new Vector2(105, 56), SwitchLanguage, true, Teal);
            if (UsePortraitLayout)
            {
                MakeButton("workerCounter", "", new Vector2(80, -10), new Vector2(184, 50), OpenWorkers, false, new Color(0.10f, 0.18f, 0.25f, 0.94f), true);
                workerCountText = labels["workerCounter"];
                workerCountText.fontSize = 22;
                workerCountText.resizeTextMaxSize = 22;
            }
            GameObject statusPill = Panel("Shop status", Vector2.zero, Vector2.zero, new Vector2(18, 18), new Vector2(540, 91), new Color(0.10f, 0.18f, 0.25f, 0.84f));
            statusPill.GetComponent<Image>().raycastTarget = false;
            Label("selected", "", new Vector2(38, 59), new Vector2(500, 35), 26, TextAnchor.MiddleLeft, Color.white);
            Label("stats", "", new Vector2(38, 25), new Vector2(500, 30), 20, TextAnchor.MiddleLeft, Cream);
            Button upgradeLauncher = MakeButton("upgrades", "", Vector2.zero, new Vector2(178, 76), ToggleUpgrades, false, Coral);
            RectTransform launcherRect = upgradeLauncher.GetComponent<RectTransform>();
            launcherRect.anchorMin = launcherRect.anchorMax = new Vector2(1f, 0f);
            launcherRect.pivot = new Vector2(1f, 0f);
            launcherRect.anchoredPosition = new Vector2(-20f, 22f);
            MakeButton("rewards", "", new Vector2(610, 22), new Vector2(185, 76), ToggleRewards, false, new Color(0.48f, 0.47f, 0.73f));
            MakeButton("cityMap", "", new Vector2(410, 22), new Vector2(185, 76), ToggleCityPanel, false, new Color(0.24f, 0.54f, 0.52f));
            MakeButton("applianceTab", "", new Vector2(16, -83), new Vector2(180, 54), () => SelectShop(0), false, Coral, true);
            MakeButton("phoneTab", "", new Vector2(204, -83), new Vector2(180, 54), () => SelectShop(1), false, Teal, true);
            MakeButton("computerTab", "", new Vector2(392, -83), new Vector2(180, 54), () => SelectShop(2), false, new Color(0.52f,0.48f,0.77f), true);
            MakeButton("bicycleTab", "", new Vector2(580, -83), new Vector2(180, 54), () => SelectShop(3), false, new Color(0.38f,0.62f,0.42f), true);
            foreach (string tab in new[] { "applianceTab", "phoneTab", "computerTab", "bicycleTab" })
            {
                Text tabText = labels[tab];
                tabText.fontSize = 23;
                tabText.resizeTextMaxSize = 23;
                tabText.resizeTextMinSize = 16;
            }
            objectiveCard = new GameObject("Objective card", typeof(RectTransform), typeof(Image));
            objectiveCard.transform.SetParent(safeRoot, false);
            RectTransform objectiveRect = objectiveCard.GetComponent<RectTransform>();
            objectiveRect.anchorMin = objectiveRect.anchorMax = new Vector2(1f, 1f);
            objectiveRect.pivot = new Vector2(0f, 1f);
            objectiveRect.anchoredPosition = new Vector2(-742f, -83f);
            objectiveRect.sizeDelta = new Vector2(720f, 54f);
            Image objectiveImage = objectiveCard.GetComponent<Image>();
            objectiveImage.sprite = RoundedUiSprite();
            objectiveImage.type = Image.Type.Sliced;
            objectiveImage.color = new Color(0.98f, 0.96f, 0.88f, 0.9f);
            objectiveImage.raycastTarget = false;
            objectiveText = Label("objective", "", new Vector2(-742, -83), new Vector2(720, 54), 22, TextAnchor.MiddleRight, Navy, true);
            if (UsePortraitLayout)
            {
                AddHudCurrencyIcon(coinPill.transform, 8, new Color(1f, 0.82f, 0.30f));
                AddHudCurrencyIcon(diamondPill.transform, 9, new Color(0.40f, 0.87f, 0.98f));
                GameObject goalIcon = new GameObject("Goal icon", typeof(RectTransform), typeof(Image));
                goalIcon.transform.SetParent(objectiveCard.transform, false);
                RectTransform goalIconRect = goalIcon.GetComponent<RectTransform>();
                goalIconRect.anchorMin = goalIconRect.anchorMax = goalIconRect.pivot = new Vector2(0f, 0.5f);
                goalIconRect.anchoredPosition = new Vector2(13f, 0f);
                goalIconRect.sizeDelta = new Vector2(26f, 26f);
                Image goalImage = goalIcon.GetComponent<Image>();
                goalImage.sprite = MobileIconFactory.Icon(1);
                goalImage.color = Teal;
                goalImage.raycastTarget = false;
                GameObject progress = new GameObject("Goal progress", typeof(RectTransform), typeof(Image));
                progress.transform.SetParent(objectiveCard.transform, false);
                objectiveProgressFill = progress.GetComponent<RectTransform>();
                objectiveProgressFill.anchorMin = objectiveProgressFill.anchorMax = objectiveProgressFill.pivot = new Vector2(0f, 0f);
                objectiveProgressFill.anchoredPosition = new Vector2(7f, 3f);
                objectiveProgressFill.sizeDelta = new Vector2(0f, 4f);
                Image progressImage = progress.GetComponent<Image>();
                progressImage.sprite = RoundedUiSprite();
                progressImage.type = Image.Type.Sliced;
                progressImage.color = Teal;
                progressImage.raycastTarget = false;
            }
            noticeText = Label("notice", "", new Vector2(-1030, -179), new Vector2(610, 68), 28, TextAnchor.MiddleCenter, Navy, true);
            noticeToast = WrapNoticeInToast(noticeText);
            BuildBoostButton();
            AddStoreEntryToDiamonds(diamondPill);
            // The counter label is a later canvas sibling and otherwise intercepts taps on the shop entry.
            diamondText.raycastTarget = false;
            BuildHudLogo();
            if (UsePortraitLayout) BuildMobileNavigation();
            BuildUpgradesPanel();
            BuildSettingsPanel();
            BuildProfilePanel();
            BuildGoalsPanel();
            BuildWorkerPanel();
            BuildRewardsPanel();
            BuildCityPanel();
            BuildCityCelebrationPanel();
            BuildInvestmentPanel();
            BuildStorePanel();
            BuildOfflinePanel();
            BuildCompanyPanel();
            BuildMiniGamePanel();
            BuildQuickFixDial();
            BuildCampaignPanel();
            BuildMoveCityPanel();
            if (UsePortraitLayout)
            {
                ApplyPortraitLayout(titlePill, playerPill, coinPill, diamondPill, statusPill, objectiveCard);
                LayoutBoostButtonForPortrait();
                // World taps and the upgrade button are the primary actions; the tutorial stays in the settings help.
            }
            BuildBrandSplash();
        }

        // Dark rounded pill behind the notice text; shown only while a message is up.
        private GameObject WrapNoticeInToast(Text text)
        {
            RectTransform source = text.rectTransform;
            GameObject toast = new GameObject("Notice toast", typeof(RectTransform), typeof(Image));
            RectTransform rect = toast.GetComponent<RectTransform>();
            rect.SetParent(source.parent, false);
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.anchoredPosition = source.anchoredPosition;
            rect.sizeDelta = source.sizeDelta;
            Image image = toast.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = new Color(0.10f, 0.18f, 0.25f, 0.92f);
            image.raycastTarget = false;
            source.SetParent(rect, false);
            source.anchorMin = Vector2.zero;
            source.anchorMax = Vector2.one;
            source.pivot = new Vector2(0.5f, 0.5f);
            source.offsetMin = new Vector2(20f, 4f);
            source.offsetMax = new Vector2(-20f, -4f);
            text.color = Color.white;
            text.raycastTarget = false;
            toast.SetActive(false);
            return toast;
        }

        private Image CreateBrandImage(Transform parent, Vector2 position, Vector2 size)
        {
            Texture2D texture = Resources.Load<Texture2D>("Brand/RepairTownLogo");
            if (texture == null) return null;
            GameObject logo = new GameObject("Repair Town mascot", typeof(RectTransform), typeof(Image));
            logo.transform.SetParent(parent, false);
            RectTransform rect = logo.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = logo.GetComponent<Image>();
            image.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private void BuildBrandSplash()
        {
            splashOverlay = Panel("Brand opening", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Navy);
            splashOverlay.AddComponent<CanvasGroup>();
            CreateBrandImage(splashOverlay.transform, new Vector2(0f, 95f), new Vector2(480f, 480f));
            ModalLabel("splashTitle", new Vector2(0f, -230f), new Vector2(720f, 76f), 48, Color.white, splashOverlay.transform);
            ModalLabel("splashHint", new Vector2(0f, -302f), new Vector2(700f, 54f), 24, Cream, splashOverlay.transform);
            ModalLabel("splashCredit", new Vector2(0f, -420f), new Vector2(700f, 40f), 20, new Color(1f, 1f, 1f, 0.72f), splashOverlay.transform);
            splashOverlay.SetActive(!smokeMode && !renderMode);
        }

        private IEnumerator ShowBrandSplash()
        {
            CanvasGroup group = splashOverlay.GetComponent<CanvasGroup>();
            // Built before the HUD buttons, so lift it above them (the hourglass showed through on city loads).
            splashOverlay.transform.SetAsLastSibling();
            if (hourglass != null) hourglass.gameObject.SetActive(false);
            float until = Time.unscaledTime + 1.7f;
            while (Time.unscaledTime < until) yield return null;
            float fade = 0f;
            while (fade < 0.35f)
            {
                fade += Time.unscaledDeltaTime;
                group.alpha = 1f - Mathf.Clamp01(fade / 0.35f);
                yield return null;
            }
            splashOverlay.SetActive(false);
        }

        private void BuildMobileNavigation()
        {
            GameObject tray = new GameObject("Mobile navigation tray", typeof(RectTransform), typeof(Image));
            tray.transform.SetParent(safeRoot, false);
            RectTransform trayRect = tray.GetComponent<RectTransform>();
            trayRect.anchorMin = new Vector2(0f, 0f);
            trayRect.anchorMax = new Vector2(1f, 0f);
            trayRect.pivot = new Vector2(0.5f, 0f);
            trayRect.anchoredPosition = new Vector2(0f, 0f);
            trayRect.sizeDelta = new Vector2(0f, 88f);
            Image trayImage = tray.GetComponent<Image>();
            trayImage.sprite = RoundedUiSprite();
            trayImage.type = Image.Type.Sliced;
            trayImage.color = new Color(0.98f, 0.97f, 0.92f, 0.96f);
            trayImage.raycastTarget = false;
            MakeButton("mobileMap", "", new Vector2(12, 12), new Vector2(204, 64), ToggleCityPanel, false, Navy);
            MakeButton("mobileGoals", "", new Vector2(236, 12), new Vector2(204, 64), ToggleGoalsPanel, false, Navy);
            MakeButton("mobileWorkers", "", new Vector2(460, 12), new Vector2(204, 64), OpenWorkers, false, Navy);
            MakeButton("mobileRewards", "", new Vector2(684, 12), new Vector2(204, 64), ToggleRewards, false, Navy);
            MakeButton("mobileShop", "", new Vector2(684, 12), new Vector2(204, 64), OpenShopPanel, false, Navy);
            string[] navKeys = { "mobileMap", "mobileGoals", "mobileWorkers", "mobileRewards", "mobileShop" };
            string[] navArt = { "city", "goals", "people", "gift", "storefront" };
            Color[] navColors = { Coral, Teal, new Color(0.38f, 0.58f, 0.77f), new Color(0.77f, 0.59f, 0.27f), new Color(0.62f, 0.42f, 0.82f) };
            for (int i = 0; i < navKeys.Length; i++)
            {
                Transform parent = buttons[navKeys[i]].transform;
                Text caption = labels[navKeys[i]];
                RectTransform captionRect = caption.rectTransform;
                captionRect.anchorMin = captionRect.anchorMax = captionRect.pivot = new Vector2(0.5f, 0.5f);
                captionRect.anchoredPosition = new Vector2(0, -20);
                captionRect.sizeDelta = new Vector2(185, 34);
                caption.fontSize = 19;
                caption.resizeTextMinSize = 16;
                caption.resizeTextMaxSize = 19;
                caption.color = Navy;
                parent.GetComponent<Image>().color = i == 0 ? new Color(0.99f, 0.89f, 0.79f) : new Color(1f, 0.995f, 0.97f);
                GameObject badge = new GameObject("Navigation icon badge", typeof(RectTransform), typeof(Image));
                badge.transform.SetParent(parent, false);
                RectTransform badgeRect = badge.GetComponent<RectTransform>();
                badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(0.5f, 0.5f);
                badgeRect.anchoredPosition = new Vector2(0, 8);
                badgeRect.sizeDelta = new Vector2(39, 39);
                Image badgeImage = badge.GetComponent<Image>();
                badgeImage.sprite = MobileIconFactory.Circle();
                badgeImage.color = navColors[i];
                badgeImage.raycastTarget = false;
                if (UiArtIcon(navArt[i]) != null)
                {
                    badgeImage.sprite = RoundedUiSprite();
                    badgeImage.type = Image.Type.Sliced;
                    badgeImage.color = new Color(1f, 0.96f, 0.85f);
                }
                GameObject symbol = new GameObject("Navigation icon", typeof(RectTransform), typeof(Image));
                symbol.transform.SetParent(badge.transform, false);
                RectTransform symbolRect = symbol.GetComponent<RectTransform>();
                symbolRect.anchorMin = symbolRect.anchorMax = symbolRect.pivot = new Vector2(0.5f, 0.5f);
                symbolRect.anchoredPosition = Vector2.zero;
                symbolRect.sizeDelta = new Vector2(52, 52);
                Image symbolImage = symbol.GetComponent<Image>();
                symbolImage.sprite = UiArtIcon(navArt[i]) ?? (i < 4 ? MobileIconFactory.Icon(i) : GiftSprite());
                symbolImage.color = Color.white;
                symbolImage.raycastTarget = false;
            }
            MakeButton("mobileInvest", "", new Vector2(570, 100), new Vector2(148, 58), OpenInvestmentPanel, false, Teal);
            MakeButton("mobileManage", "", new Vector2(727, 100), new Vector2(158, 58), ToggleUpgrades, false, Coral);
        }

        private static void AddHudCurrencyIcon(Transform parent, int kind, Color tint)
        {
            GameObject icon = new GameObject("Currency icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(parent, false);
            RectTransform rect = icon.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(14f, 0f);
            rect.sizeDelta = new Vector2(38f, 38f);
            Image image = icon.GetComponent<Image>();
            image.sprite = UiArtIcon(kind == 8 ? "coin" : "gem") ?? MobileIconFactory.Icon(kind);
            image.color = image.sprite == MobileIconFactory.Icon(kind) ? tint : Color.white;
            image.raycastTarget = false;
        }

        private void BuildInvestmentPanel()
        {
            investmentPanel = Panel("Renovation screen backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.08f, 0.13f, 0.24f));
            GameObject card = new GameObject("Appliance workshop renovation", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(investmentPanel.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 12f);
            rect.sizeDelta = new Vector2(-24f, 570f);
            Image image = card.GetComponent<Image>();
            image.sprite = RoundedUiSprite(); image.type = Image.Type.Sliced; image.color = Cream;
            AddModalHeader(card.transform, new Vector2(0f, 224f), new Vector2(840f, 88f));
            ModalLabel("investmentTitle", new Vector2(-30, 224), new Vector2(650, 55), 32, Color.white, card.transform);
            ModalLabel("constructionStatus", new Vector2(0, 158), new Vector2(710, 38), 22, Road, card.transform);
            Button investmentClose = MakeButton("investmentClose", "×", Vector2.zero, new Vector2(64, 58), () => { investmentPanel.SetActive(false); RefreshAll(); }, false, Coral, false, card.transform);
            SetUiRect(investmentClose.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -12), new Vector2(64, 58));
            for (int i = 0; i < BuildingInvestment.PartCount; i++)
            {
                int partIndex = i;
                Button categoryButton = MakeButton("renovationPart" + i, "", Vector2.zero, Vector2.zero, () => SelectRenovationPart((RenovationPart)partIndex), false, Teal, false, card.transform);
                RectTransform categoryRect = categoryButton.GetComponent<RectTransform>();
                bool left = i % 2 == 0;
                categoryRect.anchorMin = new Vector2(left ? 0f : 0.5f, 0.5f);
                categoryRect.anchorMax = new Vector2(left ? 0.5f : 1f, 0.5f);
                categoryRect.pivot = new Vector2(0f, 0.5f);
                categoryRect.anchoredPosition = new Vector2(left ? 18f : 9f, 105 - i / 2 * 86);
                categoryRect.sizeDelta = new Vector2(-27f, 76f);
                StyleRenovationCard(categoryButton, i);
            }
            ModalLabel("investmentProgress", new Vector2(0, -142), new Vector2(730, 48), 25, Navy, card.transform);
            ModalLabel("investmentBenefit", new Vector2(0, -188), new Vector2(730, 42), 21, Road, card.transform);
            MakeButton("investSmall", "", new Vector2(-250, -245), new Vector2(205, 58), () => ContributeRenovation(BuildingInvestment.SmallContribution), false, Coral, false, card.transform);
            MakeButton("investLarge", "", new Vector2(0, -245), new Vector2(205, 58), () => ContributeRenovation(BuildingInvestment.LargeContribution), false, Coral, false, card.transform);
            MakeButton("investMax", "", new Vector2(250, -245), new Vector2(205, 58), () => ContributeRenovation(long.MaxValue), false, Coral, false, card.transform);
            investmentPanel.SetActive(false);
        }

        private void StyleRenovationCard(Button button, int index)
        {
            button.GetComponent<Image>().color = new Color(1f, 0.995f, 0.97f);
            Text caption = labels["renovationPart" + index];
            caption.color = Navy;
            caption.alignment = TextAnchor.MiddleLeft;
            caption.fontSize = 22;
            caption.resizeTextMaxSize = 22;
            caption.rectTransform.offsetMin = new Vector2(59f, 15f);
            caption.rectTransform.offsetMax = new Vector2(-9f, -2f);

            GameObject badge = new GameObject("Part number badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(button.transform, false);
            RectTransform badgeRect = badge.GetComponent<RectTransform>();
            badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(0f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(12f, 0f);
            badgeRect.sizeDelta = new Vector2(39f, 39f);
            Image badgeImage = badge.GetComponent<Image>();
            badgeImage.sprite = MobileIconFactory.Circle();
            badgeImage.color = Teal;
            badgeImage.raycastTarget = false;
            renovationBadgeImages[index] = badgeImage;
            ModalLabel("renovationNumber" + index, Vector2.zero, new Vector2(38f, 38f), 21, Color.white, badge.transform);
            Text number = labels["renovationNumber" + index];
            number.text = (index + 1).ToString();
            number.raycastTarget = false;

            GameObject track = new GameObject("Part progress track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(button.transform, false);
            RectTransform trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0f);
            trackRect.pivot = new Vector2(0f, 0f);
            trackRect.offsetMin = new Vector2(60f, 7f);
            trackRect.offsetMax = new Vector2(-14f, 14f);
            Image trackImage = track.GetComponent<Image>();
            trackImage.sprite = RoundedUiSprite();
            trackImage.type = Image.Type.Sliced;
            trackImage.color = new Color(0.80f, 0.84f, 0.82f);
            trackImage.raycastTarget = false;

            GameObject progress = new GameObject("Part progress fill", typeof(RectTransform), typeof(Image));
            progress.transform.SetParent(track.transform, false);
            RectTransform progressRect = progress.GetComponent<RectTransform>();
            progressRect.anchorMin = Vector2.zero;
            progressRect.anchorMax = Vector2.one;
            progressRect.offsetMin = progressRect.offsetMax = Vector2.zero;
            Image progressImage = progress.GetComponent<Image>();
            progressImage.sprite = RoundedUiSprite();
            progressImage.type = Image.Type.Filled;
            progressImage.fillMethod = Image.FillMethod.Horizontal;
            progressImage.color = Teal;
            progressImage.raycastTarget = false;
            renovationProgressImages[index] = progressImage;
        }

        private void BuildWorkerPanel()
        {
            workerPanel = Panel("Worker backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.13f, 0.64f));
            GameObject card = new GameObject("Worker card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(workerPanel.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(680f, 680f);
            Image workerBackground = card.GetComponent<Image>();
            workerBackground.sprite = RoundedUiSprite(); workerBackground.type = Image.Type.Sliced; workerBackground.color = Cream;
            AddModalHeader(card.transform, new Vector2(0f, 283f), new Vector2(650f, 96f));
            ModalLabel("workerTitle", new Vector2(-35, 283), new Vector2(480, 65), 35, Color.white, card.transform);
            AddWorkerNameInput(card.transform);
            MakeButton("workerClose", "×", new Vector2(275, 285), new Vector2(65, 60), CloseWorkerPanel, false, Coral, false, card.transform);
            ModalLabel("workerHint", new Vector2(0, 128), new Vector2(550, 65), 24, Road, card.transform);
            // Gold first; diamonds are the quicker alternative underneath.
            MakeButton("workerCoinSkill", "", new Vector2(0, 50), new Vector2(560, 80), TrainWorkerWithCoins, false, Coral, false, card.transform);
            MakeButton("workerCoinHire", "", new Vector2(0, -38), new Vector2(560, 80), HireWorkerWithCoins, false, new Color(0.85f, 0.62f, 0.22f), false, card.transform);
            MakeButton("workerSkill", "", new Vector2(0, -126), new Vector2(560, 80), UpgradeWorker, false, Teal, false, card.transform);
            MakeButton("workerHire", "", new Vector2(0, -214), new Vector2(560, 80), HireWorker, false, new Color(0.30f, 0.62f, 0.85f), false, card.transform);
            StyleUpgradeRow("workerCoinSkill", 8, Coral);
            StyleUpgradeRow("workerCoinHire", 2, new Color(0.85f, 0.62f, 0.22f));
            StyleUpgradeRow("workerSkill", 5, Teal);
            StyleUpgradeRow("workerHire", 2, new Color(0.30f, 0.62f, 0.85f));
            ModalLabel("workerHireHint", new Vector2(0, -298), new Vector2(550, 58), 21, Road, card.transform);
            workerPanel.SetActive(false);
        }

        private void BuildRewardsPanel()
        {
            rewardsPanel = Panel("Rewards backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.13f, 0.70f));
            GameObject card = new GameObject("Rewards card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(rewardsPanel.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(730f, 900f);
            Image rewardsBackground = card.GetComponent<Image>();
            rewardsBackground.sprite = RoundedUiSprite(); rewardsBackground.type = Image.Type.Sliced; rewardsBackground.color = Cream;
            AddModalHeader(card.transform, new Vector2(0f, 380f), new Vector2(700f, 92f));
            ModalLabel("rewardsTitle", new Vector2(0, 380), new Vector2(630, 65), 37, Color.white, card.transform);
            ModalLabel("rewardsHint", new Vector2(0, 305), new Vector2(630, 70), 23, Road, card.transform);
            MakeButton("miniGameLink", "", new Vector2(0, 210), new Vector2(570, 80), OpenArcadeCorner, false, Coral, false, card.transform);
            StyleUpgradeRow("miniGameLink", 5, Coral);
            MakeButton("dailyDiamond", "", new Vector2(0, 110), new Vector2(570, 80), () => { rewardsPanel.SetActive(false); SelectShop(0); OpenInvestmentPanel(); }, false, Teal, false, card.transform);
            MakeButton("adDiamonds", "", new Vector2(0, 10), new Vector2(570, 80), WatchDiamondAd, false, Gold, false, card.transform);
            MakeButton("dailyRewardsLink", "", new Vector2(0, -90), new Vector2(570, 80), ToggleGoalsPanel, false, new Color(0.38f, 0.58f, 0.77f), false, card.transform);
            MakeButton("cityRewardsLink", "", new Vector2(0, -190), new Vector2(570, 80), ToggleCityPanel, false, new Color(0.50f, 0.48f, 0.72f), false, card.transform);
            MakeButton("friendsLink", "", new Vector2(0, -290), new Vector2(570, 80), () => { rewardsPanel.SetActive(false); OpenFriendsPanel(); }, false, new Color(0.62f, 0.42f, 0.82f), false, card.transform);
            StyleUpgradeRow("friendsLink", 2, new Color(0.62f, 0.42f, 0.82f));
            StyleUpgradeRow("dailyDiamond", 9, Teal);
            StyleUpgradeRow("adDiamonds", 9, Gold);
            StyleUpgradeRow("dailyRewardsLink", 1, new Color(0.38f, 0.58f, 0.77f));
            StyleUpgradeRow("cityRewardsLink", 0, new Color(0.50f, 0.48f, 0.72f));
            MakeButton("rewardsClose", "", new Vector2(0, -400), new Vector2(570, 68), ToggleRewards, false, Coral, false, card.transform);
            rewardsPanel.SetActive(false);
        }

        private void BuildCityPanel()
        {
            cityPanel = Panel("City map backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.13f, 0.78f));
            GameObject card = new GameObject("Old Quarter progress", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(cityPanel.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(780f, 980f);
            Image image = card.GetComponent<Image>();
            image.sprite = RoundedUiSprite(); image.type = Image.Type.Sliced; image.color = Cream;
            AddModalHeader(card.transform, new Vector2(0f, 415f), new Vector2(750f, 95f));
            ModalLabel("cityTitle", new Vector2(0, 415), new Vector2(690, 60), 38, Color.white, card.transform);
            ModalLabel("cityProgress", new Vector2(0, 350), new Vector2(690, 65), 30, Navy, card.transform);
            cityProgressImage = AddProgressTrack(card.transform, new Vector2(0f, 315f), new Vector2(640f, 10f), Teal);
            ModalLabel("cityRequirements", new Vector2(0, 255), new Vector2(690, 125), 22, Road, card.transform);
            AddModalSection(card.transform, new Vector2(0f, 110f), new Vector2(670f, 146f));
            ModalLabel("cityStoreOne", new Vector2(0, 150), new Vector2(690, 50), 25, Navy, card.transform);
            MakeButton("cityStoreOneUpgrade", "", new Vector2(0, 95), new Vector2(620, 65), () => UpgradeResaleStore(0), false, Teal, false, card.transform);
            StyleUpgradeRow("cityStoreOneUpgrade", 7, Teal);
            AddModalSection(card.transform, new Vector2(0f, -25f), new Vector2(670f, 146f));
            ModalLabel("cityStoreTwo", new Vector2(0, 15), new Vector2(690, 50), 25, Navy, card.transform);
            MakeButton("cityStoreTwoUpgrade", "", new Vector2(0, -40), new Vector2(620, 65), () => UpgradeResaleStore(1), false, Coral, false, card.transform);
            StyleUpgradeRow("cityStoreTwoUpgrade", 7, Coral);
            AddModalSection(card.transform, new Vector2(0f, -160f), new Vector2(670f, 146f));
            ModalLabel("cityFinalHint", new Vector2(0, -125), new Vector2(690, 60), 23, Navy, card.transform);
            MakeButton("cityFinal", "", new Vector2(0, -190), new Vector2(620, 65), ClaimCityFinalContract, false, new Color(0.77f, 0.58f, 0.24f), false, card.transform);
            StyleUpgradeRow("cityFinal", 3, new Color(0.77f, 0.58f, 0.24f));
            MakeButton("nextCity", "", new Vector2(0, -270), new Vector2(620, 65), () =>
            {
                if (!CityRules.CanMove(save)) return;
                cityPanel.SetActive(false);
                moveCityPanel.SetActive(true);
                RefreshAll();
            }, false, Teal, false, card.transform);
            MakeButton("cityClose", "", new Vector2(0, -375), new Vector2(620, 70), ToggleCityPanel, false, Navy, false, card.transform);
            cityPanel.SetActive(false);
        }

        private static void AddModalSection(Transform parent, Vector2 position, Vector2 size)
        {
            GameObject section = new GameObject("Modal section", typeof(RectTransform), typeof(Image));
            section.transform.SetParent(parent, false);
            RectTransform rect = section.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = section.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = new Color(1f, 0.995f, 0.97f);
            image.raycastTarget = false;
        }

        private static Image AddProgressTrack(Transform parent, Vector2 position, Vector2 size, Color tint)
        {
            GameObject track = new GameObject("Progress track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(parent, false);
            RectTransform rect = track.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image background = track.GetComponent<Image>();
            background.sprite = RoundedUiSprite();
            background.type = Image.Type.Sliced;
            background.color = new Color(0.78f, 0.83f, 0.80f);
            background.raycastTarget = false;
            GameObject fill = new GameObject("Progress fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            Image image = fill.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.color = tint;
            image.raycastTarget = false;
            return image;
        }

        private void BuildCityCelebrationPanel()
        {
            cityCelebrationPanel = Panel("City completion celebration", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.09f, 0.14f, 0.88f));
            GameObject card = new GameObject("Master of Old Quarter badge", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(cityCelebrationPanel.transform, false);
            cityCelebrationCard = card.GetComponent<RectTransform>();
            cityCelebrationCard.anchorMin = cityCelebrationCard.anchorMax = cityCelebrationCard.pivot = new Vector2(0.5f, 0.5f);
            cityCelebrationCard.sizeDelta = new Vector2(760f, 610f);
            Image background = card.GetComponent<Image>();
            background.sprite = RoundedUiSprite(); background.type = Image.Type.Sliced; background.color = Cream;
            ModalLabel("celebrationStar", new Vector2(0, 180), new Vector2(540, 140), 110, new Color(0.83f, 0.59f, 0.19f), card.transform);
            StarImage(card.transform, new Vector2(0, 180), 130f, new Color(0.93f, 0.66f, 0.19f));
            ModalLabel("celebrationTitle", new Vector2(0, 70), new Vector2(680, 90), 39, Navy, card.transform);
            ModalLabel("celebrationReward", new Vector2(0, -30), new Vector2(680, 85), 27, Road, card.transform);
            ModalLabel("celebrationNext", new Vector2(0, -105), new Vector2(680, 70), 24, Road, card.transform);
            MakeButton("celebrationClose", "", new Vector2(0, -215), new Vector2(560, 80), () => { cityCelebrationPanel.SetActive(false); cityPanel.SetActive(true); RefreshAll(); }, false, Teal, false, card.transform);
            cityCelebrationPanel.SetActive(false);
        }

        private IEnumerator AnimateCityCelebration()
        {
            float elapsed = 0f;
            while (elapsed < 0.42f && cityCelebrationPanel.activeSelf)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / 0.42f);
                float overshoot = 1f + 0.08f * Mathf.Sin(t * Mathf.PI);
                cityCelebrationCard.localScale = Vector3.one * Mathf.Lerp(0.72f, overshoot, t);
                yield return null;
            }
            cityCelebrationCard.localScale = Vector3.one;
        }

        private void ApplyPortraitLayout(GameObject titlePill, GameObject playerPill, GameObject coinPill, GameObject diamondPill, GameObject statusPill, GameObject objectiveCard)
        {
            mobileStatusPill = statusPill;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(900, 1600);
            scaler.matchWidthOrHeight = 0f;
            titlePill.SetActive(false);
            labels["title"].gameObject.SetActive(false);
            playerPill.SetActive(false);
            playerText.gameObject.SetActive(false);
            SetUiRect(coinPill.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-194, -10), new Vector2(184, 50));
            SetUiRect(coinText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-197, -11), new Vector2(178, 48));
            coinText.alignment = TextAnchor.MiddleRight;
            coinText.rectTransform.sizeDelta = new Vector2(142, 48);
            SetUiRect(diamondPill.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -10), new Vector2(174, 50));
            SetUiRect(diamondText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-13, -11), new Vector2(168, 48));
            diamondText.alignment = TextAnchor.MiddleRight;
            diamondText.rectTransform.sizeDelta = new Vector2(130, 48);
            SetUiRect(buttons["settings"].GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -10), new Vector2(54, 50));
            buttons["language"].gameObject.SetActive(false);
            foreach (string tab in new[] { "applianceTab", "phoneTab", "computerTab", "bicycleTab", "upgrades", "rewards", "cityMap" }) buttons[tab].gameObject.SetActive(false);
            SetUiRect(objectiveCard.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -70), new Vector2(485, 46));
            SetUiRect(objectiveText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(53, -72), new Vector2(433, 42));
            objectiveText.alignment = TextAnchor.MiddleLeft;
            SetUiRect(noticeToast.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(600f, 54f));
            noticeText.fontSize = 24;
            noticeText.resizeTextMaxSize = 24;
            // safeRoot already ends at the safe area (iPhone home bar). Only Android navigation bars that Unity
            // does not report in Screen.safeArea need extra room; earlier both were added and left a gap.
            float safeBottom = Screen.safeArea.yMin * 900f / Mathf.Max(1, Screen.width); // portrait canvas is 900 units wide
            float bottomInset = Application.platform == RuntimePlatform.Android ? Mathf.Max(0f, 120f - safeBottom) : 0f;
            LayoutBottomBar(statusPill, bottomInset, safeBottom);
            // Solid top counters: the town no longer shows through them.
            foreach (GameObject pill in new[] { coinPill, diamondPill, buttons["workerCounter"].gameObject })
            {
                Image pillImage = pill.GetComponent<Image>();
                Color pillColor = pillImage.color;
                pillColor.a = 1f;
                pillImage.color = pillColor;
            }
            objectiveCard.GetComponent<Image>().color = new Color(0.99f, 0.97f, 0.90f, 0.98f);
            investmentPanel.transform.GetChild(0).GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 12f + bottomInset);
            RectTransform upgradesCard = upgradesPanel.transform.GetChild(0).GetComponent<RectTransform>();
            upgradesCard.sizeDelta = new Vector2(770, 820);
            foreach (string key in new[] { "station", "speed", "queue", "phone", "decor" })
                buttons[key].GetComponent<RectTransform>().sizeDelta = new Vector2(680, 82);
            workerPanel.transform.GetChild(0).GetComponent<RectTransform>().sizeDelta = new Vector2(720, 680);
            settingsPanel.transform.GetChild(0).GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 120);
        }

        private static void SetUiRect(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void SetStretchWidth(RectTransform rect, float left, float right, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, top);
            rect.sizeDelta = new Vector2(-left - right, height);
        }

        private static void SetBottomStatus(RectTransform rect, float left, float widthAdjustment, float bottom, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(left, bottom);
            rect.sizeDelta = new Vector2(widthAdjustment, height);
        }

        private void SetPortraitTab(string key, int index)
        {
            RectTransform rect = buttons[key].GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(index * 0.25f, 1f);
            rect.anchorMax = new Vector2((index + 1) * 0.25f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(8f, -143f);
            rect.sizeDelta = new Vector2(-16f, 55f);
        }

        private void BuildUpgradesPanel()
        {
            upgradesPanel = Panel("Upgrades backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.13f, 0.64f));
            GameObject card = new GameObject("Workshop upgrades card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(upgradesPanel.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(860f, 820f);
            Image image = card.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = Cream;
            GameObject upgradeHeader = new GameObject("Workshop management header", typeof(RectTransform), typeof(Image));
            upgradeHeader.transform.SetParent(card.transform, false);
            RectTransform upgradeHeaderRect = upgradeHeader.GetComponent<RectTransform>();
            upgradeHeaderRect.anchorMin = upgradeHeaderRect.anchorMax = upgradeHeaderRect.pivot = new Vector2(0.5f, 0.5f);
            upgradeHeaderRect.anchoredPosition = new Vector2(0f, 336f); upgradeHeaderRect.sizeDelta = new Vector2(740f, 105f);
            Image upgradeHeaderImage = upgradeHeader.GetComponent<Image>();
            upgradeHeaderImage.sprite = RoundedUiSprite(); upgradeHeaderImage.type = Image.Type.Sliced; upgradeHeaderImage.color = Navy;
            ModalLabel("upgradesTitle", new Vector2(-35, 339), new Vector2(640, 58), 37, Color.white, card.transform);
            MakeButton("upgradesClose", "", new Vector2(320, 339), new Vector2(65, 57), ToggleUpgrades, false, Coral, false, card.transform);
            ModalLabel("upgradeSummary", new Vector2(0, 260), new Vector2(730, 45), 24, Road, card.transform);
            MakeButton("station", "", new Vector2(0, 180), new Vector2(680, 82), AddStation, false, Coral, false, card.transform);
            MakeButton("speed", "", new Vector2(0, 90), new Vector2(680, 82), UpgradeSpeed, false, Teal, false, card.transform);
            MakeButton("queue", "", new Vector2(0, 0), new Vector2(680, 82), UpgradeQueue, false, new Color(0.38f, 0.58f, 0.77f), false, card.transform);
            MakeButton("phone", "", new Vector2(0, -90), new Vector2(680, 82), UnlockNextShop, false, new Color(0.77f, 0.59f, 0.27f), false, card.transform);
            MakeButton("decor", "", new Vector2(0, -180), new Vector2(680, 82), BuyDecor, false, new Color(0.50f, 0.48f, 0.72f), false, card.transform);
            MakeButton("night", "", new Vector2(0, -270), new Vector2(680, 82), BuyNightShift, false, new Color(0.30f, 0.30f, 0.58f), false, card.transform);
            StyleUpgradeRow("station", 4, Coral);
            StyleUpgradeRow("speed", 5, Teal);
            StyleUpgradeRow("queue", 6, new Color(0.38f, 0.58f, 0.77f));
            StyleUpgradeRow("phone", 7, new Color(0.77f, 0.59f, 0.27f));
            StyleUpgradeRow("decor", 3, new Color(0.50f, 0.48f, 0.72f));
            StyleUpgradeRow("night", 5, new Color(0.30f, 0.30f, 0.58f));
            ModalLabel("upgradeHint", new Vector2(0, -352), new Vector2(760, 58), 22, Road, card.transform);
            upgradesPanel.SetActive(false);
        }

        private void StyleUpgradeRow(string key, int iconKind, Color accent)
        {
            Button row = buttons[key];
            row.GetComponent<Image>().color = new Color(0.995f, 0.99f, 0.955f);
            Text caption = labels[key];
            caption.color = Navy;
            caption.alignment = TextAnchor.MiddleLeft;
            caption.fontSize = 26;
            caption.resizeTextMaxSize = 26;
            RectTransform captionRect = caption.rectTransform;
            captionRect.offsetMin = new Vector2(105f, 5f);
            captionRect.offsetMax = new Vector2(-18f, -5f);

            GameObject badge = new GameObject("Upgrade icon badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(row.transform, false);
            RectTransform badgeRect = badge.GetComponent<RectTransform>();
            badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(0f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(20f, 0f);
            badgeRect.sizeDelta = new Vector2(62f, 62f);
            Image badgeImage = badge.GetComponent<Image>();
            badgeImage.sprite = MobileIconFactory.Circle();
            badgeImage.color = accent;
            badgeImage.raycastTarget = false;

            string artKey = key == "station" ? "toolbox" : key == "speed" ? "stopwatch" :
                key == "queue" ? "people" : key == "phone" ? "storefront" :
                key == "decor" ? "roller" : key == "night" ? "moon" :
                key == "manager" ? "manage" : null;
            Sprite illustratedIcon = artKey == null ? null : UiArtIcon(artKey);
            if (illustratedIcon != null) badgeImage.enabled = false;

            GameObject symbol = new GameObject("Upgrade icon", typeof(RectTransform), typeof(Image));
            symbol.transform.SetParent(badge.transform, false);
            RectTransform symbolRect = symbol.GetComponent<RectTransform>();
            symbolRect.anchorMin = symbolRect.anchorMax = symbolRect.pivot = new Vector2(0.5f, 0.5f);
            symbolRect.sizeDelta = illustratedIcon != null ? new Vector2(66f, 66f) : new Vector2(39f, 39f);
            Image symbolImage = symbol.GetComponent<Image>();
            symbolImage.sprite = illustratedIcon ?? MobileIconFactory.Icon(iconKind);
            symbolImage.color = Color.white;
            symbolImage.raycastTarget = false;
            Image rowFace = row.GetComponent<Image>();
            rowFace.sprite = RoundedUiSprite();
            rowFace.type = Image.Type.Sliced;
            row.gameObject.AddComponent<RowDecor>().Init(caption, CoinSprite(), MobileIconFactory.Icon(9), CandyButtonSprite(), accent);
        }

        private static void AddModalHeader(Transform parent, Vector2 position, Vector2 size)
        {
            GameObject header = new GameObject("Modal header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(parent, false);
            RectTransform rect = header.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = header.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = Navy;
            image.raycastTarget = false;
        }

        private void BuildSettingsPanel()
        {
            settingsPanel = Panel("Settings backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.13f, 0.84f));
            GameObject card = new GameObject("Settings card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(settingsPanel.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(760f, 940f);
            Image settingsBackground = card.GetComponent<Image>();
            settingsBackground.sprite = RoundedUiSprite(); settingsBackground.type = Image.Type.Sliced; settingsBackground.color = Cream;
            GameObject settingsHeader = new GameObject("Settings header", typeof(RectTransform), typeof(Image));
            settingsHeader.transform.SetParent(card.transform, false);
            RectTransform headerRect = settingsHeader.GetComponent<RectTransform>();
            headerRect.anchorMin = headerRect.anchorMax = headerRect.pivot = new Vector2(0.5f, 0.5f);
            headerRect.anchoredPosition = new Vector2(0, 385); headerRect.sizeDelta = new Vector2(728, 130);
            Image headerImage = settingsHeader.GetComponent<Image>();
            headerImage.sprite = RoundedUiSprite(); headerImage.type = Image.Type.Sliced; headerImage.color = Navy;
            CreateBrandImage(card.transform, new Vector2(-285, 385), new Vector2(100, 100));
            ModalLabel("settingsTitle", new Vector2(50, 407), new Vector2(535, 60), 38, Color.white, card.transform);
            ModalLabel("settingsHint", new Vector2(50, 355), new Vector2(535, 47), 21, Cream, card.transform);
            ModalLabel("cityNameLabel", new Vector2(0, 186), new Vector2(580, 45), 24, Navy, card.transform);
            cityInput = MakeNameInput("City name", new Vector2(0, 127), card.transform);
            ModalLabel("nicknameLabel", new Vector2(0, 56), new Vector2(580, 45), 24, Navy, card.transform);
            nicknameInput = MakeNameInput("Nickname", new Vector2(0, -3), card.transform);
            ModalLabel("settingsLanguageLabel", new Vector2(0, -67), new Vector2(580, 42), 23, Road, card.transform);
            MakeButton("settingsTurkish", "Türkçe", new Vector2(-147, -116), new Vector2(280, 66), () => SetLanguage("tr"), false, Teal, false, card.transform);
            MakeButton("settingsEnglish", "English", new Vector2(147, -116), new Vector2(280, 66), () => SetLanguage("en"), false, Navy, false, card.transform);
            MakeButton("settingsSound", "", new Vector2(-147, -205), new Vector2(280, 66), ToggleMusic, false, new Color(0.38f, 0.58f, 0.77f), false, card.transform);
            MakeButton("settingsDay", "", new Vector2(147, -205), new Vector2(280, 66), ToggleDayCycle, false, new Color(0.96f, 0.66f, 0.25f), false, card.transform);
            MakeButton("settingsPhoto", "", new Vector2(147, -280), new Vector2(280, 66), EnterPhotoMode, false, Coral, false, card.transform);
            MakeButton("settingsProfile", "", new Vector2(-147, -280), new Vector2(280, 66), ToggleProfile, false, new Color(0.50f, 0.48f, 0.72f), false, card.transform);
            StyleUpgradeRow("settingsSound", 10, new Color(0.38f, 0.58f, 0.77f));
            StyleUpgradeRow("settingsDay", 0, new Color(0.96f, 0.66f, 0.25f));
            StyleUpgradeRow("settingsProfile", 2, Teal);
            StyleUpgradeRow("settingsPhoto", 0, Coral);
            MakeButton("settingsPrivacy", "", new Vector2(147, -355), new Vector2(280, 66), OpenPrivacy, false, Navy, false, card.transform);
            StyleUpgradeRow("settingsPrivacy", 2, Navy);
            MakeButton("settingsHaptics", "", new Vector2(-147, -355), new Vector2(280, 66), ToggleHaptics, false, new Color(0.36f, 0.62f, 0.55f), false, card.transform);
            StyleUpgradeRow("settingsHaptics", 10, new Color(0.36f, 0.62f, 0.55f));
            BuildAudioVolumeControls(card.transform);
            MakeButton("settingsTutorial", "", new Vector2(-147, -428), new Vector2(280, 58), ReplayTutorial, false, Teal, false, card.transform);
            MakeButton("settingsClose", "", new Vector2(147, -428), new Vector2(280, 58), ToggleSettings, false, Coral, false, card.transform);
            settingsPanel.SetActive(false);
        }

        private void BuildProfilePanel()
        {
            profilePanel = Panel("Profile backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.13f, 0.86f));
            GameObject card = new GameObject("Player profile card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(profilePanel.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(760f, 830f);
            Image background = card.GetComponent<Image>();
            background.sprite = RoundedUiSprite(); background.type = Image.Type.Sliced; background.color = Cream;
            AddModalHeader(card.transform, new Vector2(0f, 340f), new Vector2(730f, 95f));
            ModalLabel("profileTitle", new Vector2(0f, 340f), new Vector2(630f, 65f), 40, Color.white, card.transform);
            GameObject avatar = new GameObject("Profile monogram", typeof(RectTransform), typeof(Image));
            avatar.transform.SetParent(card.transform, false);
            RectTransform avatarRect = avatar.GetComponent<RectTransform>();
            avatarRect.anchorMin = avatarRect.anchorMax = avatarRect.pivot = new Vector2(0.5f, 0.5f);
            avatarRect.anchoredPosition = new Vector2(0f, 233f); avatarRect.sizeDelta = new Vector2(116f, 116f);
            Image avatarImage = avatar.GetComponent<Image>();
            avatarImage.sprite = MobileIconFactory.Circle(); avatarImage.color = Teal;
            ModalLabel("profileAvatar", new Vector2(0f, 233f), new Vector2(100f, 100f), 58, Color.white, card.transform);
            ModalLabel("profileName", new Vector2(0f, 142f), new Vector2(660f, 55f), 34, Navy, card.transform);
            ModalLabel("profileCity", new Vector2(0f, 92f), new Vector2(660f, 45f), 23, Road, card.transform);
            string[] statKeys = { "profileLevel", "profileRepairs", "profileEarnings", "profileTime" };
            Color[] tileColors = { Teal, Coral, new Color(0.50f, 0.48f, 0.72f), new Color(0.38f, 0.58f, 0.77f) };
            int[] tileIcons = { 0, 4, 8, 5 };
            for (int i = 0; i < statKeys.Length; i++)
            {
                GameObject tile = new GameObject("Profile stat " + statKeys[i], typeof(RectTransform), typeof(Image));
                tile.transform.SetParent(card.transform, false);
                RectTransform tileRect = tile.GetComponent<RectTransform>();
                tileRect.anchorMin = tileRect.anchorMax = tileRect.pivot = new Vector2(0.5f, 0.5f);
                tileRect.anchoredPosition = new Vector2(i % 2 == 0 ? -172f : 172f, i < 2 ? -16f : -160f);
                tileRect.sizeDelta = new Vector2(314f, 124f);
                Image tileImage = tile.GetComponent<Image>();
                tileImage.sprite = RoundedUiSprite(); tileImage.type = Image.Type.Sliced; tileImage.color = new Color(1f, 0.995f, 0.97f);
                tileImage.raycastTarget = false;
                ModalLabel(statKeys[i], tileRect.anchoredPosition + new Vector2(33f, 0f), new Vector2(224f, 105f), 25, Navy, card.transform);
                AddProfileStatIcon(tile.transform, tileIcons[i], tileColors[i]);
            }
            ModalLabel("profileFootnote", new Vector2(0f, -258f), new Vector2(650f, 36f), 20, Road, card.transform);
            MakeButton("profileClose", "", new Vector2(0f, -340f), new Vector2(570f, 72f), ToggleProfile, false, Coral, false, card.transform);
            profilePanel.SetActive(false);
        }

        private static void AddProfileStatIcon(Transform parent, int kind, Color tint)
        {
            GameObject badge = new GameObject("Profile stat badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(parent, false);
            RectTransform rect = badge.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(-107f, 0f);
            rect.sizeDelta = new Vector2(62f, 62f);
            Image image = badge.GetComponent<Image>();
            image.sprite = MobileIconFactory.Circle();
            image.color = tint;
            image.raycastTarget = false;
            GameObject symbol = new GameObject("Profile stat icon", typeof(RectTransform), typeof(Image));
            symbol.transform.SetParent(badge.transform, false);
            RectTransform symbolRect = symbol.GetComponent<RectTransform>();
            symbolRect.anchorMin = symbolRect.anchorMax = symbolRect.pivot = new Vector2(0.5f, 0.5f);
            symbolRect.sizeDelta = new Vector2(39f, 39f);
            Image symbolImage = symbol.GetComponent<Image>();
            symbolImage.sprite = MobileIconFactory.Icon(kind);
            symbolImage.color = Color.white;
            symbolImage.raycastTarget = false;
        }

        private void BuildGoalsPanel()
        {
            goalsPanel = Panel("Goals backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.13f, 0.82f));
            GameObject card = new GameObject("Daily and town goals card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(goalsPanel.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(760f, 830f);
            Image background = card.GetComponent<Image>();
            background.sprite = RoundedUiSprite(); background.type = Image.Type.Sliced; background.color = Cream;
            AddModalHeader(card.transform, new Vector2(0f, 342f), new Vector2(730f, 93f));
            ModalLabel("goalsTitle", new Vector2(0f, 342f), new Vector2(650f, 65f), 39, Color.white, card.transform);
            ModalLabel("goalsMain", new Vector2(0f, 272f), new Vector2(670f, 54f), 24, Road, card.transform);
            ModalLabel("goalsCity", new Vector2(0f, 218f), new Vector2(670f, 46f), 22, Road, card.transform);
            for (int i = 0; i < DailyMissions.Count; i++)
            {
                int index = i;
                float y = 110f - i * 137f;
                GameObject row = new GameObject("Daily goal row " + i, typeof(RectTransform), typeof(Image));
                row.transform.SetParent(card.transform, false);
                RectTransform rowRect = row.GetComponent<RectTransform>();
                rowRect.anchorMin = rowRect.anchorMax = rowRect.pivot = new Vector2(0.5f, 0.5f);
                rowRect.anchoredPosition = new Vector2(0f, y); rowRect.sizeDelta = new Vector2(690f, 119f);
                Image rowImage = row.GetComponent<Image>();
                rowImage.sprite = RoundedUiSprite(); rowImage.type = Image.Type.Sliced;
                rowImage.color = new Color(1f, 0.995f, 0.97f, 1f);
                rowImage.raycastTarget = false;
                ModalLabel("dailyGoal" + i, new Vector2(-70f, y + 8f), new Vector2(390f, 76f), 22, Navy, card.transform);
                labels["dailyGoal" + i].alignment = TextAnchor.MiddleLeft;
                AddDailyGoalProgress(row.transform, i);
                MakeButton("dailyClaim" + i, "", new Vector2(245f, y), new Vector2(160f, 68f), () => ClaimDailyMission(index), false, i == 2 ? new Color(0.50f, 0.48f, 0.72f) : Teal, false, card.transform);
            }
            ModalLabel("goalsReset", new Vector2(0f, -302f), new Vector2(680f, 35f), 20, Road, card.transform);
            MakeButton("goalsClose", "", new Vector2(0f, -361f), new Vector2(570f, 65f), ToggleGoalsPanel, false, Navy, false, card.transform);
            goalsPanel.SetActive(false);
        }

        private void AddDailyGoalProgress(Transform row, int index)
        {
            GameObject badge = new GameObject("Daily goal badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(row, false);
            RectTransform badgeRect = badge.GetComponent<RectTransform>();
            badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(0.5f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(-294f, 7f);
            badgeRect.sizeDelta = new Vector2(46f, 46f);
            Image badgeImage = badge.GetComponent<Image>();
            badgeImage.sprite = MobileIconFactory.Circle();
            badgeImage.color = index == 2 ? new Color(0.50f, 0.48f, 0.72f) : Teal;
            badgeImage.raycastTarget = false;
            GameObject symbol = new GameObject("Daily goal symbol", typeof(RectTransform), typeof(Image));
            symbol.transform.SetParent(badge.transform, false);
            RectTransform symbolRect = symbol.GetComponent<RectTransform>();
            symbolRect.anchorMin = symbolRect.anchorMax = symbolRect.pivot = new Vector2(0.5f, 0.5f);
            symbolRect.sizeDelta = new Vector2(30f, 30f);
            Image symbolImage = symbol.GetComponent<Image>();
            symbolImage.sprite = MobileIconFactory.Icon(index == 2 ? 8 : 1);
            symbolImage.color = Color.white;
            symbolImage.raycastTarget = false;

            GameObject track = new GameObject("Daily goal progress track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(row, false);
            RectTransform trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = trackRect.anchorMax = trackRect.pivot = new Vector2(0.5f, 0.5f);
            trackRect.anchoredPosition = new Vector2(-70f, -46f);
            trackRect.sizeDelta = new Vector2(385f, 7f);
            Image trackImage = track.GetComponent<Image>();
            trackImage.sprite = RoundedUiSprite();
            trackImage.type = Image.Type.Sliced;
            trackImage.color = new Color(0.80f, 0.84f, 0.82f);
            trackImage.raycastTarget = false;
            GameObject fill = new GameObject("Daily goal progress fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            Image fillImage = fill.GetComponent<Image>();
            fillImage.sprite = RoundedUiSprite();
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.color = index == 2 ? new Color(0.50f, 0.48f, 0.72f) : Teal;
            fillImage.raycastTarget = false;
            dailyGoalProgressImages[index] = fillImage;
        }

        private InputField MakeNameInput(string objectName, Vector2 position, Transform parent)
        {
            GameObject fieldObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(InputField));
            fieldObject.transform.SetParent(parent, false);
            RectTransform rect = fieldObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(580, 70);
            Image background = fieldObject.GetComponent<Image>();
            background.sprite = RoundedUiSprite();
            background.type = Image.Type.Sliced;
            background.color = Color.white;
            GameObject textObject = new GameObject("Input text", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(fieldObject.transform, false);
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(24, 6); textRect.offsetMax = new Vector2(-24, -6);
            Text text = textObject.GetComponent<Text>();
            text.font = font; text.fontSize = 27; text.alignment = TextAnchor.MiddleLeft; text.color = Navy;
            text.supportRichText = false;
            InputField input = fieldObject.GetComponent<InputField>();
            input.targetGraphic = background;
            input.textComponent = text;
            input.characterLimit = 18;
            input.lineType = InputField.LineType.SingleLine;
            input.onEndEdit.AddListener(_ => CommitNames());
            return input;
        }

        private void ModalLabel(string key, Vector2 position, Vector2 size, int fontSize, Color color, Transform parent)
        {
            GameObject obj = new GameObject(key, typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            Text label = obj.GetComponent<Text>();
            label.font = key == "celebrationStar" ? symbolFont : fontSize >= 32 ? headlineFont : font;
            label.fontSize = fontSize; label.alignment = TextAnchor.MiddleCenter; label.color = color;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 18; label.resizeTextMaxSize = fontSize;
            labels[key] = label;
        }

        private GameObject Panel(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(safeRoot, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.pivot = new Vector2(0, anchorMax.y > 0.5f ? 1 : 0);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = obj.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            return obj;
        }

        private static Sprite RoundedUiSprite()
        {
            if (roundedUiSprite != null) return roundedUiSprite;
            // Big corners (30 canvas units) and a slight top-to-bottom shade, so cards read as soft objects, not boxes.
            const int size = 96;
            const float radius = 30f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(radius - x - 0.5f, 0f, x - (size - radius) + 0.5f);
                float dy = Mathf.Max(radius - y - 0.5f, 0f, y - (size - radius) + 0.5f);
                float alpha = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(238f, 255f, y / (float)(size - 1)));
                pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            roundedUiSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(32, 32, 32, 32));
            return roundedUiSprite;
        }

        private Text Label(string key, string value, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment, Color color, bool rightAnchor = false)
        {
            GameObject obj = new GameObject(key, typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(safeRoot, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rightAnchor ? new Vector2(1, 1) : new Vector2(0, position.y < 0 ? 1 : 0);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = rightAnchor ? new Vector2(0, 1) : new Vector2(0, position.y < 0 ? 1 : 0);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            Text label = obj.GetComponent<Text>();
            label.font = key == "coins" || key == "diamonds" || key == "selected" || key == "title" ? buttonFont : font;
            label.fontSize = fontSize; label.alignment = alignment; label.color = color; label.text = value;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 18; label.resizeTextMaxSize = fontSize;
            labels[key] = label;
            return label;
        }

        private Button MakeButton(string key, string title, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action, bool rightAnchor, Color color, bool topAnchor = false, Transform parent = null)
        {
            GameObject obj = new GameObject(key, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent == null ? safeRoot : parent, false);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = parent != null ? new Vector2(0.5f, 0.5f) : rightAnchor ? new Vector2(1, 1) : topAnchor ? new Vector2(0, 1) : new Vector2(0, 0);
            rect.anchorMax = rect.anchorMin;
            rect.pivot = parent != null ? new Vector2(0.5f, 0.5f) : rightAnchor || topAnchor ? new Vector2(0, 1) : Vector2.zero;
            rect.anchoredPosition = position; rect.sizeDelta = size;
            Image image = obj.GetComponent<Image>();
            image.sprite = CandyButtonSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            Button button = obj.GetComponent<Button>();
            Shadow shadow = obj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.04f, 0.10f, 0.15f, 0.30f);
            shadow.effectDistance = new Vector2(0f, -5f);
            Outline border = obj.AddComponent<Outline>();
            border.effectColor = new Color(0.11f, 0.16f, 0.25f, 0.45f);
            border.effectDistance = new Vector2(2f, -2f);
            obj.AddComponent<ButtonPressFeedback>();
            button.onClick.AddListener(() => PlaySound(buttonSound));
            button.onClick.AddListener(action);
            GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textObj.transform.SetParent(obj.transform, false);
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(8, 3); textRect.offsetMax = new Vector2(-8, -3);
            Text text = textObj.GetComponent<Text>();
            text.font = buttonFont; text.fontSize = 28; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white; text.text = title;
            text.resizeTextForBestFit = true; text.resizeTextMinSize = 19; text.resizeTextMaxSize = 28;
            labels[key] = text; buttons[key] = button;
            return button;
        }

        private string ResaleUpgradeLabel(ResaleStoreSave store, int index)
        {
            int factor = index + 1;
            if (!store.unlocked) return T("openStore") + "  " + (index == 0 ? 750 : 1400);
            if (store.shelves < 3) return T("storeShelves") + " " + (store.shelves + 1) + "/3  " + 180 * (store.shelves + 1) * factor;
            if (store.storage < 3) return T("storeStorage") + " " + (store.storage + 1) + "/3  " + 220 * (store.storage + 1) * factor;
            if (store.sales < 3) return T("storeSales") + " " + (store.sales + 1) + "/3  " + 260 * (store.sales + 1) * factor;
            return T("storeMax");
        }

        private UIManager uiManager;
        private string numberCultureLanguage;

        // "N0" follows the thread culture, so an English game on a Turkish phone showed 1.957 instead of 1,957.
        private void ApplyNumberCulture()
        {
            if (save == null || numberCultureLanguage == save.language) return;
            numberCultureLanguage = save.language;
            System.Globalization.CultureInfo culture = new System.Globalization.CultureInfo(save.language == "tr" ? "tr-TR" : "en-US");
            System.Globalization.CultureInfo.CurrentCulture = culture;
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = culture;
        }

        private void RefreshAll()
        {
            ApplyNumberCulture();
            if (uiManager == null) uiManager = new UIManager(this);
            uiManager.RefreshAll();
            RefreshMonetizationUi();
            RefreshCompanyUi();
            RefreshMiniGameUi();
            RefreshDecorUi();
            RefreshSkyUi();
            RefreshNightShiftUi();
            RefreshShopUi();
            RefreshManagerRow();
            RefreshResalePanel();
            RefreshSkipTray();
            RefreshArcadeUi();
            RefreshConstructionCard();
            RefreshRoofSigns();
            RefreshFriendsUi();
            RefreshCustomizeRows();
            RefreshApprenticeRow();
            ApplyUpgradePage();
        }
        private void Notice(string message)
        {
            if (noticeText == null || ShiftReportOpen) return;
            noticeText.text = message;
            noticeUntil = Time.time + 2.2f;
            if (noticeToast != null) { noticeToast.SetActive(true); noticeToast.transform.SetAsLastSibling(); }
        }

        private string T(string key)
        {
            bool tr = save.language == "tr";
            switch (key)
            {
                case "title": return tr ? "Tamirci Mahallesi" : "Repair Town";
                case "splashHint": return tr ? "KÜÇÜK BİR ATÖLYEDEN BÜYÜK BİR MAHALLEYE" : "FROM ONE WORKSHOP TO A THRIVING TOWN";
                case "workersShort": return tr ? "Usta" : "Crew";
                case "hireWorker": return tr ? "Yeni usta işe al" : "Hire a technician";
                case "hireWithDiamonds": return tr ? "Elmasla usta al" : "Hire with diamonds";
                case "workerLimit": return tr ? "Usta sınırı 5/5" : "Crew limit 5/5";
                case "workerHireHint": return tr ? "Her tezgâh kendi ustasıyla gelir. Ek usta boştaki tezgâha yardım eder: tamirler %25 hızlanır, inşaat kısalır." : "Every bench comes with its technician. Extra crew help at busy benches: repairs 25% faster, shorter construction.";
                case "constructionPrepare": return tr ? "6 parçayı altınla tamamla; inşaat başlasın." : "Fund all 6 parts with gold to start construction.";
                case "constructionStarted": return tr ? "İnşaat başladı!" : "Construction started!";
                case "constructionInProgress": return tr ? "İnşaat sürüyor" : "Building in progress";
                case "stationBenefit": return tr ? "Yeni usta ve tezgâh" : "New technician and bench";
                case "speedBenefit": return tr ? "Tamirler daha hızlı biter" : "Repairs finish faster";
                case "queueBenefit": return tr ? "Daha fazla müşteri sırada bekler" : "More customers can wait in line";
                case "newShopBenefit": return tr ? "Mahallene yeni bir atölye ekle" : "Open another workshop in your town";
                case "mobileMap": return tr ? "Şehir" : "Town";
                case "mobileGoals": return tr ? "Hedefler" : "Goals";
                case "mobileWorkers": return tr ? "Ustalar" : "Workers";
                case "mobileRewards": return tr ? "Ödüller" : "Rewards";
                case "mobileInvest": return tr ? "Yenile" : "Renovate";
                case "mobileManage": return tr ? "Yönet" : "Manage";
                case "renovationTitle": return tr ? "EV ATÖLYESİ YENİLEME" : "HOME WORKSHOP RENOVATION";
                case "renovationProgress": return tr ? "Yenileme" : "Renovation";
                case "renovationFloor": return tr ? "Zemin" : "Floor";
                case "renovationLighting": return tr ? "Işıklar" : "Lighting";
                case "renovationShelves": return tr ? "Raflar" : "Shelves";
                case "renovationWorkbenches": return tr ? "Tezgâhlar" : "Workbenches";
                case "renovationEquipment": return tr ? "Ekipman" : "Equipment";
                case "renovationExterior": return tr ? "Cephe" : "Exterior";
                case "renovationBenefit0": return tr ? "Müşteri akışı +%2" : "Customer flow +2%";
                case "renovationBenefit1": return tr ? "Tamir hızı +%6" : "Repair speed +6%";
                case "renovationBenefit2": return tr ? "Tamir geliri +%8" : "Repair income +8%";
                case "renovationBenefit3": return tr ? "Tamir hızı +%10" : "Repair speed +10%";
                case "renovationBenefit4": return tr ? "Tamir geliri +%12" : "Repair income +12%";
                case "renovationBenefit5": return tr ? "Müşteri akışı +%10" : "Customer flow +10%";
                case "renovationComplete": return tr ? "Atölye seviye 2! +2 elmas" : "Workshop level 2! +2 diamonds";
                case "cityShort": return tr ? "Şehir" : "City";
                case "oldQuarter": return tr ? "ESKİ ÇARŞI" : "OLD QUARTER";
                case "oldQuarterBadge": return tr ? "ESKİ ÇARŞI'NIN USTASI" : "MASTER OF OLD QUARTER";
                case "cityProgress": return tr ? "Şehir tamamlama" : "City completion";
                case "cityRequirements": return tr ? "Atölyeler, iki satış mağazası, sonlu geliştirmeler,\nana görevler ve final sözleşmesi tamamlanmalı." : "Finish workshops, both resale stores, finite upgrades,\nmain goals and the final contract.";
                case "cityWorkshopCount": return tr ? "Atölyeler" : "Workshops";
                case "cityStoreCount": return tr ? "Mağazalar" : "Stores";
                case "cityMainGoals": return tr ? "Ana hedefler" : "Main goals";
                case "cityUpgradeReminder": return tr ? "Şehir hedefleri isteğe bağlı; yeni şehir için dükkânları aç" : "City goals are optional; open businesses for the next map";
                case "cityDevelopment": return tr ? "Şehir seviyesi" : "City level";
                case "electronicsStore": return tr ? "İkinci el elektronik" : "Used electronics";
                case "furnishingsStore": return tr ? "İkinci el ev eşyası" : "Used furnishings";
                case "openStore": return tr ? "Mağazayı aç" : "Open store";
                case "storeShelves": return tr ? "Rafları geliştir" : "Upgrade shelves";
                case "storeStorage": return tr ? "Depoyu geliştir" : "Upgrade storage";
                case "storeSales": return tr ? "Satış kapasitesi" : "Sales capacity";
                case "storeMax": return tr ? "Mağaza tamamlandı" : "Store complete";
                case "storeManage": return tr ? "Mağaza" : "Manage";
                case "cityFinalHint": return tr ? "Final siparişi · toplam tamir" : "Final order · total repairs";
                case "cityFinalClaim": return tr ? "Final sözleşmesini teslim et · +1200 altın +5 elmas" : "Complete final contract · +1200 coins +5 diamonds";
                case "cityFinalDone": return tr ? "Final sözleşmesi tamamlandı" : "Final contract complete";
                case "modernCenterLocked": return tr ? "Dükkânları aç veya itibar kazan" : "Open businesses or earn reputation";
                case "modernCenterSoon": return tr ? "Modern Merkez açıldı · yeni bölüm yakında" : "Modern Center unlocked · chapter coming soon";
                case "cityCompleted": return tr ? "Eski Çarşı'nın Ustası! +2500 altın +20 elmas" : "Master of Old Quarter! +2500 coins +20 diamonds";
                case "defaultPlayer": return tr ? "Tamirci" : "Repairer";
                case "cityNameLabel": return tr ? "Şehir adı" : "Town name";
                case "nicknameLabel": return tr ? "Oyuncu adı" : "Player name";
                case "rewards": return tr ? "Ödüller" : "Rewards";
                case "rewardsTitle": return tr ? "ELMAS VE ÖDÜLLER" : "DIAMONDS & REWARDS";
                case "rewardsHint": return tr ? "Atölye seviyeleri ve sözleşmelerden elmas kazan." : "Earn diamonds from workshop levels and contracts.";
                case "renovationRewardLink": return tr ? "Atölyeyi seviye 2 yap · +2 elmas" : "Reach workshop level 2 · +2 diamonds";
                case "renovationRewardClaimed": return tr ? "Seviye 2 ödülü alındı" : "Level 2 reward claimed";
                case "dailyDiamond": return tr ? "Günlük +1 elmas al" : "Claim daily +1 diamond";
                case "dailyClaimed": return tr ? "Günlük elmas alındı" : "Daily diamond claimed";
                case "dailyRewardsLink": return tr ? "Günlük görev ödülleri" : "Daily task rewards";
                case "cityRewardsLink": return tr ? "Şehir sözleşmesi ödülleri" : "Town contract rewards";
                case "coins": return tr ? "altın" : "gold";
                case "diamonds": return tr ? "elmas" : "diamonds";
                case "worker": return tr ? "Usta" : "Worker";
                case "workerHint": return tr ? "Kişisel tamir hızı" : "Personal repair speed";
                case "workerUpgrade": return tr ? "Elmasla hızlı eğit" : "Train with diamonds";
                case "tapHint": return tr ? "Atölyeye dokun: yükselt   •   Ustaya dokun: beceri" : "Tap workshop: upgrades   •   Tap worker: skill";
                case "notEnoughDiamonds": return tr ? "Yeterli elmas yok" : "Not enough diamonds";
                case "offlineEarned": return tr ? "Sen yokken kazanıldı:" : "Earned while away:";
                case "appliances": return tr ? "Ev Aletleri" : "Appliances";
                case "phones": return tr ? "Telefon Servisi" : "Phone Repair";
                case "phonesLocked": return tr ? "Telefon • kilitli" : "Phones • locked";
                case "computers": return tr ? "Bilgisayar" : "Computers";
                case "computersLocked": return tr ? "Bilgisayar • kilitli" : "Computers • locked";
                case "bicycles": return tr ? "Bisiklet" : "Bicycles";
                case "bicyclesLocked": return tr ? "Bisiklet • kilitli" : "Bicycles • locked";
                case "stations": return tr ? "istasyon" : "stations";
                case "repair": return tr ? "tamir" : "repair";
                case "queue": return tr ? "sıra" : "queue";
                case "queueUpgrade": return tr ? "Bekleme alanı" : "Waiting area";
                case "settingsShort": return tr ? "Ayarlar" : "Settings";
                case "upgrades": return tr ? "Yükselt" : "Upgrade";
                case "upgradesTitle": return tr ? "ATÖLYEYİ GELİŞTİR" : "UPGRADE WORKSHOP";
                case "upgradeHint": return tr ? "Yükseltmeler bu dükkân için geçerlidir." : "Upgrades apply to this workshop.";
                case "settingsTitle": return tr ? "OYUN AYARLARI" : "GAME SETTINGS";
                case "settingsHint": return (tr ? "Takosware · Tarık Çetintürk · sürüm " : "Takosware · Tarık Çetintürk · version ") + Application.version;
                case "profileOpen": return tr ? "Oyuncu profili" : "Player profile";
                case "profileTitle": return tr ? "OYUNCU PROFİLİ" : "PLAYER PROFILE";
                case "profileLevel": return tr ? "ŞEHİR SEVİYESİ" : "TOWN LEVEL";
                case "profileRepairs": return tr ? "TOPLAM TAMİR" : "TOTAL REPAIRS";
                case "profileEarnings": return tr ? "KAZANÇ*" : "EARNINGS*";
                case "profileTime": return tr ? "OYUN SÜRESİ*" : "PLAY TIME*";
                case "profileFootnote": return tr ? "* Kazanç ve süre bu sürümden itibaren kaydedilir." : "* Earnings and time are tracked from this version.";
                case "goalsTitle": return tr ? "GÜNLÜK HEDEFLER" : "DAILY GOALS";
                case "dailyGoal0": return tr ? "5 eşya tamir et" : "Repair 5 items";
                case "dailyGoal1": return tr ? "15 eşya tamir et" : "Repair 15 items";
                case "dailyGoal2": return tr ? "300 altın kazan" : "Earn 300 coins";
                case "dailyClaim": return tr ? "AL" : "CLAIM";
                case "dailyTaken": return tr ? "ALINDI" : "CLAIMED";
                case "dailyWait": return tr ? "BEKLE" : "WAIT";
                case "dailyClaimedNotice": return tr ? "Günlük ödül alındı" : "Daily reward claimed";
                case "dailyAllClaimed": return tr ? "Günlük hedefler tamam! +1 elmas ve demir sandık" : "Daily goals complete! +1 diamond and an iron chest";
                case "goalsReset": return tr ? "Her gün UTC 00:00'da yenilenir. Üçünü bitir: +1 elmas + demir sandık." : "Resets daily at 00:00 UTC. Complete all three: +1 diamond + an iron chest.";
                case "languageSetting": return tr ? "Dil" : "Language";
                case "soundSetting": return tr ? "Tüm sesler" : "All sound";
                case "on": return tr ? "Açık" : "On";
                case "off": return tr ? "Kapalı" : "Off";
                case "continue": return tr ? "OYUNA DÖN" : "BACK TO GAME";
                case "lost": return tr ? "kaçan" : "lost";
                case "queueFull": return tr ? "Kuyruk dolu, müşteri gitti" : "Queue full, customer left";
                case "locked": return tr ? "Dükkan kilitli" : "Shop locked";
                case "max": return "MAX";
                case "boostOffer": return tr ? "2x gelir · reklam" : "2x income · ad";
                case "boostStarted": return tr ? "2x gelir başladı!" : "2x income started!";
                case "adNoReward": return tr ? "Ödül için reklamı sonuna kadar izle" : "Watch the whole ad to get the reward";
                case "adDiamonds": return tr ? "Reklam izle: +3 elmas" : "Watch an ad: +3 diamonds";
                case "adDiamondsDone": return tr ? "Bugünkü reklam elmasları alındı" : "Today's ad diamonds are collected";
                case "adLoading": return tr ? "Reklam yükleniyor…" : "Ad loading…";
                case "storeTitle": return tr ? "MAĞAZA" : "SHOP";
                case "storeHint": return tr ? "Satın aldığın her şey hemen hesabına eklenir" : "Everything you buy is added right away";
                case "storeUnavailable": return tr ? "Mağaza şu an açılamadı, sonra tekrar dene" : "The store is not available right now";
                case "storeStarter": return tr ? "Başlangıç paketi: 100 elmas + 5.000 altın + reklamsız ödüller" : "Starter pack: 100 diamonds + 5,000 gold + ad-free rewards";
                case "storeStarterOwned": return tr ? "Başlangıç paketi alındı" : "Starter pack owned";
                case "storeRemoveAds": return tr ? "Reklamsız ödüller" : "Ad-free rewards";
                case "storeRemoveAdsHint": return tr ? "Reklam ödülleri reklam izlemeden hemen verilir" : "Ad rewards are given instantly, without watching ads";
                case "storeRemoveAdsOwned": return tr ? "Reklamsız ödüller açık" : "Ad-free rewards are on";
                case "storeRestore": return tr ? "Satın alımları geri yükle" : "Restore purchases";
                case "storeLegal": return tr ? "Fiyatlar mağaza hesabının para biriminde gösterilir." : "Prices are shown in your store account currency.";
                case "purchaseThanks": return tr ? "Teşekkürler! Satın alım eklendi" : "Thank you! Your purchase is added";
                case "purchaseFailed": return tr ? "Satın alım tamamlanamadı" : "The purchase could not be completed";
                case "purchasePending": return tr ? "Satın alım onay bekliyor" : "The purchase is waiting for approval";
                case "restoreDone": return tr ? "Satın alımlar kontrol edildi" : "Purchases checked";
                case "restoreFailed": return tr ? "Geri yükleme başarısız" : "Restore failed";
                case "welcomeBack": return tr ? "TEKRAR HOŞ GELDİN" : "WELCOME BACK";
                case "offlineCollect": return tr ? "Topla" : "Collect";
                case "offlineDouble": return tr ? "2 katına çıkar (reklam izle)" : "Double it (watch an ad)";
                case "privacyRow": return tr ? "Gizlilik ve reklam" : "Privacy & ads";
                case "hapticsSetting": return tr ? "Titreşim" : "Haptics";
                case "lotOpen": return tr ? "Aç:" : "Open:";
                case "companyTitle": return tr ? "ŞİRKETİN" : "YOUR COMPANY";
                case "companyNameLabel": return tr ? "Şirket adı (dükkân tabelalarında görünür)" : "Company name (shown on shop signs)";
                case "companyColorLabel": return tr ? "Logo rengi" : "Logo colour";
                case "companyIconLabel": return tr ? "Logo simgesi" : "Logo emblem";
                case "companyEmptyHint": return tr ? "Örnek: Yıldız yaz, tabelada Yıldız Telefon Servisi olsun" : "Example: type Smith for Smith Phone Repair";
                case "companyDone": return tr ? "Kaydet ve devam et" : "Save and continue";
                case "arcadeCorner": return tr ? "Atölye Köşesi" : "Workshop Corner";
                case "miniGameRow": return tr ? "Usta Çarkı" : "Master Wheel";
                case "miniTitle": return tr ? "USTA ÇARKI" : "MASTER WHEEL";
                case "miniHint": return tr ? "İbre yeşildeyken dokun. Altın çizgi mükemmel vuruş, art arda isabet seriyi büyütür." : "Tap in the green. Hit the gold stripe for a perfect and chain hits for a streak.";
                case "miniTap": return tr ? "TAMİR ET!" : "FIX IT!";
                case "miniPlayFree": return tr ? "Oyna" : "Play";
                case "miniPlayAd": return tr ? "Reklamla oyna · 2 kat ödül" : "Play with an ad · 2× rewards";
                case "miniNoPlays": return tr ? "Bugünlük hakların bitti, yarın gel!" : "No plays left today, come back tomorrow!";
                case "campaignHud": return tr ? "TANITIM" : "PROMOTE";
                case "campaignTitle": return tr ? "REKLAM KAMPANYALARI" : "AD CAMPAIGNS";
                case "campaignHint": return tr ? "Kampanya açınca gelir ve müşteri artar; şehirdeki panolarda logon yanar." : "Campaigns raise income and footfall, and light your logo across the city.";
                case "campaignNow": return tr ? "Şu an:" : "Now:";
                case "campaignIncome": return tr ? "Gelir" : "Income";
                case "campaignDemand": return tr ? "Müşteri" : "Customers";
                case "campaignActive": return tr ? "AKTİF" : "ON";
                case "campaignByAd": return tr ? "Reklam izle" : "Watch an ad";
                case "campaignLocked": return tr ? "Bu kampanya daha büyük bir şehirde açılır" : "This campaign opens in a bigger city";
                case "campaignLockedRow": return tr ? "Büyük şehirde açılır" : "Opens in a bigger city";
                case "campaignRunning": return tr ? "Bu kampanya zaten yayında" : "This campaign is already running";
                case "campaignStarted": return tr ? "Kampanya başladı:" : "Campaign started:";
                case "campaignName0": return tr ? "El ilanı" : "Flyers";
                case "campaignName1": return tr ? "Yol kenarı panoları" : "Roadside billboards";
                case "campaignName2": return tr ? "Radyo spotu" : "Radio spot";
                case "campaignName3": return tr ? "Gazete ilanı" : "Newspaper ad";
                case "campaignName4": return tr ? "TV reklamı" : "TV commercial";
                case "campaignName5": return tr ? "Dev şehir ekranları" : "City screens";
                case "minutesShort": return tr ? "dk" : "min";
                case "adSlogan": return tr ? "HIZLI · GÜVENİLİR TAMİR" : "FAST · TRUSTED REPAIRS";
                case "moveHud": return tr ? "YENİ ŞEHİR" : "NEW CITY";
                case "moveTitle": return tr ? "YENİ ŞEHRE TAŞIN" : "MOVE TO A NEW CITY";
                case "moveBody": return tr ? "{0} tamamlandı!\n\nSıradaki durak: {1}. Gelirler ×{2}, fiyatlar ×{3}.\nŞirketin, ustaların, elmasların ve satın alımların seninle gelir; dükkânlar sıfırdan başlar." : "{0} is complete!\n\nNext stop: {1}. Income x{2}, prices x{3}.\nYour company, crew, diamonds and purchases come with you; shops start fresh.";
                case "moveConfirm": return tr ? "Taşın:" : "Move to";
                case "cityName0": return tr ? "Yeşilova Kasabası" : "Greenvale Town";
                case "cityName1": return tr ? "Liman Kenti" : "Harbour City";
                case "cityName2": return tr ? "Metropol" : "Metropolis";
                case "districtName0": return tr ? "Sahil Bulvarı" : "Seaside Boulevard";
                case "districtName1": return tr ? "Yeşil Vadi" : "Green Valley";
                case "districtName2": return tr ? "Teknoloji Parkı" : "Tech Park";
                case "districtName3": return tr ? "Karlı Tepe" : "Snowy Heights";
                case "districtName4": return tr ? "Üniversite Kampüsü" : "University Campus";
                case "districtName5": return tr ? "Sanayi Sitesi" : "Industrial Estate";
                case "cityHospital": return tr ? "HASTANE" : "HOSPITAL";
                case "cityNewspaper": return tr ? "GÜNDEM GAZETESİ" : "DAILY NEWS";
                case "storeGrocer": return tr ? "BAKKAL" : "GROCER";
                case "storeBakery": return tr ? "FIRIN" : "BAKERY";
                case "storeBarber": return tr ? "BERBER" : "BARBER";
                case "storeFlorist": return tr ? "ÇİÇEKÇİ" : "FLORIST";
                case "storeMarket": return tr ? "MARKET" : "MARKET";
                case "storeCafe": return tr ? "KAFE" : "CAFE";
                case "storePharmacy": return tr ? "ECZANE" : "PHARMACY";
                case "storeBoutique": return tr ? "BUTİK" : "BOUTIQUE";
                case "storeSupermarket": return tr ? "SÜPERMARKET" : "SUPERMARKET";
                case "storeCoffee": return tr ? "KAHVECİ" : "COFFEE";
                case "storeFashion": return tr ? "MODA" : "FASHION";
                case "storeCinema": return tr ? "SİNEMA" : "CINEMA";
                case "companySave": return tr ? "Kaydet" : "Save";
                case "companySaveFor": return tr ? "Kaydet:" : "Save for";
                case "companyCancel": return tr ? "Vazgeç" : "Cancel";
                case "dayCycle": return tr ? "Gün: 24 dk" : "Day: 24 min";
                case "dayClock": return tr ? "Gün: telefon saati" : "Day: phone clock";
                case "zoomOut": return tr ? "Şehir" : "Town";
                case "vipComing": return tr ? "VIP müşteri geliyor! Ödülü 3 kat" : "A VIP customer is coming! Pays 3x";
                case "vipDiamond": return tr ? "VIP müşteri bahşiş bıraktı: +1 elmas" : "The VIP left a tip: +1 diamond";
                case "nightShift": return tr ? "Gece mesaisi" : "Night shift";
                case "nightOwned": return tr ? "Gece mesaisi açık" : "Night shift on";
                case "nightBenefit": return tr ? "Akşamdan sonra tamirler %25 fazla kazandırır" : "Repairs pay 25% more after dark";
                case "nightBought": return tr ? "Gece mesaisi başladı! Neon tabela yandı" : "Night shift started! The neon sign is on";
                case "nightSign": return tr ? "24 SAAT" : "OPEN 24";
                case "feastGreeting": return tr ? "İYİ BAYRAMLAR" : "HAPPY HOLIDAYS";
                case "childrensDayGreeting": return tr ? "23 NİSAN KUTLU OLSUN" : "HAPPY CHILDREN'S DAY";
                case "republicGreeting": return tr ? "CUMHURİYET BAYRAMIMIZ KUTLU OLSUN" : "HAPPY REPUBLIC DAY";
                case "museum": return tr ? "MÜZE" : "MUSEUM";
                case "photoMode": return tr ? "Fotoğraf modu" : "Photo mode";
                case "photoHint": return tr ? "Kaydır, yakınlaştır, deklanşöre bas" : "Pan, zoom and press the shutter";
                case "photoSaved": return tr ? "Fotoğraf kaydedildi" : "Photo saved";
                case "photoShared": return tr ? "Paylaşmaya hazır" : "Ready to share";
                case "photoFailed": return tr ? "Fotoğraf kaydedilemedi" : "Could not save the photo";
                case "photoShareText": return tr ? "Tamirci Mahallesi'ndeki şehrime bak!" : "Look at my town in Repair Town!";
                case "rateTitle": return tr ? "Oyunu beğendin mi?" : "Enjoying Repair Town?";
                case "rateBody": return tr ? "Birkaç saniyeni ayırıp puan verirsen şehrimiz daha çok kişiye ulaşır. Teşekkürler!" : "A quick rating helps more people find our town. Thank you!";
                case "rateYes": return tr ? "Puan ver" : "Rate the game";
                case "rateLater": return tr ? "Sonra" : "Later";
                case "notifyChannel": return tr ? "Dükkân hatırlatmaları" : "Shop reminders";
                case "notifyGold": return tr ? "Ustaların sen yokken çalıştı; kasada altın birikti!" : "Your crew kept working; gold is waiting for you!";
                case "notifyDaily": return tr ? "Günlük elmasın ve görevlerin hazır." : "Your daily diamond and missions are ready.";
                case "queueFullHint": return tr ? "Sıra doldu, müşteri kaçıyor: Yönet'ten tezgâh ekle veya bekleme alanını büyüt" : "Queue full, customers are leaving: add a bench or a bigger waiting area in Manage";
                case "decorRow": return tr ? "Dekorasyon" : "Decoration";
                case "decorBenefit": return tr ? "tamir başına gelir +%6" : "+6% income per repair";
                case "decorName0": return tr ? "Yeşillik ve halı" : "Plants and rug";
                case "decorName1": return tr ? "Ahşap parke" : "Wooden floor";
                case "decorName2": return tr ? "Işıklar ve logo" : "Lights and logo";
                case "decorDone": return tr ? "Dükkân yenilendi:" : "Shop decorated:";
                case "hintManage": return tr ? "Yeterli altının var! Yönet'e dokun ve dükkânını büyüt" : "You have enough gold! Tap Manage to grow your shop";
                case "allShopsOpen": return tr ? "Tüm atölyeler açık" : "All workshops are open";
                case "addStation": return tr ? "İstasyon ekle" : "Add station";
                case "speed": return tr ? "Hızı artır" : "Faster repairs";
                case "select": return tr ? "Dükkanı seç" : "Select shop";
                case "unlockPhone": return tr ? "Telefonu aç" : "Open phones";
                case "unlockComputer": return tr ? "Bilgisayarı aç" : "Open computers";
                case "unlockBike": return tr ? "Bisiklet servisini aç" : "Open bicycle repair";
                case "goalStation": return tr ? "Hedef: ikinci istasyonu aç" : "Goal: open a second station";
                case "goalPhone": return tr ? "Hedef: telefon servisini aç" : "Goal: open phone repair";
                case "goalPhoneStation": return tr ? "Hedef: 2. telefon tezgâhı" : "Goal: 2nd phone station";
                case "goalComputer": return tr ? "Hedef: bilgisayar atölyesi" : "Goal: computer workshop";
                case "goalGrow": return tr ? "Mahalleni büyüt!" : "Grow your repair town!";
                case "mastery": return tr ? "Ustalık" : "Mastery";
                case "contract": return tr ? "Sözleşme" : "Contract";
                case "chapterSoon": return tr ? "Sonraki bölüm yakında" : "Next chapter coming soon";
                case "workerCoinTraining": return tr ? "Jetonla eğit" : "Train with coins";
                case "missionPrefix": return tr ? "Hedef:" : "Goal:";
                case "missionAppliances": return tr ? "3 ev aleti tamir et" : "Repair 3 appliances";
                case "missionSecondWorker": return tr ? "2. tezgâhı aç" : "Open 2nd station";
                case "missionPhones": return tr ? "Telefonu aç" : "Open phones";
                case "missionPhoneJobs": return tr ? "5 telefon tamir et" : "Repair 5 phones";
                case "missionPhoneWorker": return tr ? "2. telefon tezgâhı" : "2nd phone station";
                case "missionComputers": return tr ? "Bilgisayarı aç" : "Open computers";
                case "missionLaptopJobs": return tr ? "5 laptop tamir et" : "Repair 5 laptops";
                case "missionComplete": return tr ? "Hedef tamamlandı!" : "Goal complete!";
                case "needStation": return tr ? "Önce ikinci istasyonu aç" : "Open a second station first";
                case "unlockEarlier": return tr ? "Önce önceki atölyeyi aç" : "Open the previous workshop first";
                case "notEnough": return tr ? "Yeterli altın yok" : "Not enough coins";
                case "shopOpened": return tr ? "Yeni dükkan açıldı!" : "New shop opened!";
                default: return key;
            }
        }

        private static GameObject CreateItem(ItemKind kind, Transform carrier, out Renderer status)
        {
            GameObject root = new GameObject(kind + " to repair");
            root.transform.SetParent(carrier, false);
            root.transform.localPosition = new Vector3(0.4f, 1.05f, 0);
            string modelName = ModelName(kind);
            if (IsTelevision(kind))
            {
                status = BuildTelevision(kind, root.transform);
                AddBrokenSmoke(root.transform);
                return root;
            }
            if (!string.IsNullOrEmpty(modelName) && TryAttachModel(root.transform, modelName))
            {
                status = SpherePart("Repair indicator", root.transform, new Vector3(0, 0.34f, -0.1f), new Vector3(0.10f, 0.10f, 0.10f), new Color(0.94f, 0.33f, 0.27f)).GetComponent<Renderer>();
                AddBrokenSmoke(root.transform);
                return root;
            }
            Color casing = kind == ItemKind.Phone || kind == ItemKind.Laptop ? new Color(0.14f, 0.20f, 0.29f) : new Color(0.82f, 0.84f, 0.80f);
            Color broken = new Color(0.94f, 0.33f, 0.27f);
            if (kind == ItemKind.Toaster)
            {
                Part("Toaster shell", root.transform, Vector3.zero, new Vector3(0.53f, 0.30f, 0.32f), casing);
                Part("Left bread slot", root.transform, new Vector3(-0.13f, 0.16f, 0), new Vector3(0.16f, 0.025f, 0.19f), Navy);
                Part("Right bread slot", root.transform, new Vector3(0.13f, 0.16f, 0), new Vector3(0.16f, 0.025f, 0.19f), Navy);
                Part("Toaster lever", root.transform, new Vector3(0.30f, -0.02f, 0), new Vector3(0.07f, 0.17f, 0.06f), Navy);
                status = Part("Repair light", root.transform, new Vector3(0, -0.02f, -0.17f), new Vector3(0.10f, 0.07f, 0.03f), broken).GetComponent<Renderer>();
            }
            else if (kind == ItemKind.Fan)
            {
                Part("Fan base", root.transform, new Vector3(0, -0.19f, 0), new Vector3(0.34f, 0.05f, 0.24f), casing);
                Part("Fan stand", root.transform, new Vector3(0, -0.05f, 0), new Vector3(0.045f, 0.29f, 0.05f), Navy);
                SpherePart("Fan cage", root.transform, new Vector3(0, 0.13f, 0), new Vector3(0.40f, 0.40f, 0.13f), casing);
                for (int i = 0; i < 3; i++)
                {
                    GameObject pivot = new GameObject("Fan blade pivot");
                    pivot.transform.SetParent(root.transform, false);
                    pivot.transform.localPosition = new Vector3(0, 0.13f, -0.09f);
                    pivot.transform.localRotation = Quaternion.Euler(0, 0, i * 120f);
                    Part("Fan blade", pivot.transform, new Vector3(0, 0.10f, 0), new Vector3(0.07f, 0.22f, 0.025f), Teal);
                }
                status = SpherePart("Fan center", root.transform, new Vector3(0, 0.13f, -0.12f), new Vector3(0.12f, 0.12f, 0.04f), broken).GetComponent<Renderer>();
            }
            else if (kind == ItemKind.Phone || kind == ItemKind.PhonePro)
            {
                bool pro = kind == ItemKind.PhonePro;
                Part("Phone frame", root.transform, Vector3.zero, pro ? new Vector3(0.31f, 0.48f, 0.07f) : new Vector3(0.26f, 0.43f, 0.065f), pro ? new Color(0.70f, 0.74f, 0.79f) : casing);
                status = Part("Phone screen", root.transform, new Vector3(0, 0.015f, -0.04f), pro ? new Vector3(0.25f, 0.39f, 0.012f) : new Vector3(0.21f, 0.34f, 0.012f), broken).GetComponent<Renderer>();
                SpherePart("Phone camera", root.transform, new Vector3(-0.07f, 0.19f, -0.05f), new Vector3(0.025f, 0.025f, 0.015f), Navy);
                if (pro) SpherePart("Second camera", root.transform, new Vector3(0.07f, 0.19f, -0.05f), new Vector3(0.025f, 0.025f, 0.015f), Navy);
            }
            else if (kind == ItemKind.Tablet)
            {
                Part("Tablet frame", root.transform, Vector3.zero, new Vector3(0.42f, 0.56f, 0.05f), new Color(0.14f, 0.20f, 0.29f));
                status = Part("Tablet screen", root.transform, new Vector3(0, 0, -0.03f), new Vector3(0.36f, 0.48f, 0.012f), broken).GetComponent<Renderer>();
            }
            else if (kind == ItemKind.Smartwatch)
            {
                Part("Watch band", root.transform, Vector3.zero, new Vector3(0.12f, 0.36f, 0.04f), Navy);
                Part("Watch case", root.transform, new Vector3(0, 0, -0.02f), new Vector3(0.19f, 0.21f, 0.06f), new Color(0.70f, 0.74f, 0.79f));
                status = Part("Watch screen", root.transform, new Vector3(0, 0, -0.055f), new Vector3(0.15f, 0.17f, 0.012f), broken).GetComponent<Renderer>();
            }
            else if (kind == ItemKind.GameConsole)
            {
                Part("Console body", root.transform, Vector3.zero, new Vector3(0.52f, 0.12f, 0.34f), new Color(0.92f, 0.93f, 0.95f));
                Part("Console stripe", root.transform, new Vector3(0, 0.065f, 0), new Vector3(0.52f, 0.015f, 0.08f), Navy);
                Part("Controller", root.transform, new Vector3(0.12f, 0.1f, -0.22f), new Vector3(0.2f, 0.05f, 0.11f), Navy);
                status = Part("Console light", root.transform, new Vector3(-0.18f, 0, -0.175f), new Vector3(0.07f, 0.03f, 0.02f), broken).GetComponent<Renderer>();
            }
            else if (kind == ItemKind.Vacuum)
            {
                Transform vacuum = ScaledParts(root.transform, 0.6f);
                SpherePart("Vacuum body", vacuum, Vector3.zero, new Vector3(0.36f, 0.30f, 0.44f), new Color(0.93f, 0.44f, 0.33f));
                Part("Vacuum handle", vacuum, new Vector3(0, 0.36f, 0.14f), new Vector3(0.05f, 0.62f, 0.05f), Navy);
                Part("Vacuum head", vacuum, new Vector3(0, -0.16f, -0.24f), new Vector3(0.36f, 0.06f, 0.12f), Navy);
                status = SpherePart("Vacuum light", vacuum, new Vector3(0, 0.16f, -0.12f), new Vector3(0.08f, 0.08f, 0.08f), broken).GetComponent<Renderer>();
            }
            else if (kind == ItemKind.Scooter)
            {
                Transform scooter = ScaledParts(root.transform, 0.6f);
                Part("Scooter deck", scooter, new Vector3(0, -0.3f, 0), new Vector3(0.18f, 0.05f, 0.8f), new Color(0.22f, 0.69f, 0.67f));
                Part("Scooter stem", scooter, new Vector3(0, 0.08f, -0.36f), new Vector3(0.05f, 0.75f, 0.05f), Navy);
                Part("Scooter bar", scooter, new Vector3(0, 0.45f, -0.36f), new Vector3(0.42f, 0.04f, 0.04f), Navy);
                SpherePart("Scooter wheel", scooter, new Vector3(0, -0.36f, -0.38f), new Vector3(0.05f, 0.18f, 0.18f), Navy);
                SpherePart("Scooter wheel", scooter, new Vector3(0, -0.36f, 0.38f), new Vector3(0.05f, 0.18f, 0.18f), Navy);
                status = SpherePart("Scooter light", scooter, new Vector3(0, 0.36f, -0.4f), new Vector3(0.07f, 0.07f, 0.07f), broken).GetComponent<Renderer>();
            }
            else
            {
                Part("Laptop keyboard base", root.transform, new Vector3(0, -0.12f, -0.12f), new Vector3(0.62f, 0.055f, 0.43f), casing);
                Part("Keyboard", root.transform, new Vector3(0, -0.085f, -0.13f), new Vector3(0.46f, 0.012f, 0.25f), new Color(0.43f, 0.47f, 0.54f));
                Part("Screen bezel", root.transform, new Vector3(0, 0.10f, 0.12f), new Vector3(0.62f, 0.44f, 0.045f), casing);
                status = Part("Broken laptop display", root.transform, new Vector3(0, 0.10f, 0.09f), new Vector3(0.53f, 0.35f, 0.014f), broken).GetComponent<Renderer>();
                Part("Trackpad", root.transform, new Vector3(0, -0.077f, -0.30f), new Vector3(0.14f, 0.008f, 0.08f), Cream);
            }
            AddBrokenSmoke(root.transform);
            return root;
        }

        // Holder that shrinks hand-built items to the size of the imported ones.
        private static Transform ScaledParts(Transform root, float scale)
        {
            Transform parts = new GameObject("Item parts").transform;
            parts.SetParent(root, false);
            parts.localScale = Vector3.one * scale;
            return parts;
        }

        // Grey puffs above an item while it is broken (BrokenSmoke animates them).
        private static void AddBrokenSmoke(Transform item)
        {
            GameObject smoke = new GameObject("Broken smoke");
            smoke.transform.SetParent(item, false);
            smoke.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            for (int i = 0; i < 3; i++) SpherePart("Smoke puff", smoke.transform, Vector3.zero, Vector3.one * 0.1f, new Color(0.55f, 0.57f, 0.60f));
            smoke.AddComponent<BrokenSmoke>();
        }

        private static void SetBrokenSmoke(Transform item, bool visible)
        {
            Transform smoke = item.Find("Broken smoke");
            if (smoke != null) smoke.gameObject.SetActive(visible);
        }

        private static string ModelName(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Toaster: return "toaster";
                case ItemKind.Fan: return "kitchenCoffeeMachine";
                case ItemKind.Microwave: return "kitchenMicrowave";
                case ItemKind.Blender: return "kitchenBlender";
                case ItemKind.Washer: return "washer";
                case ItemKind.FridgeSmall: return "kitchenFridgeSmall";
                case ItemKind.FridgeLarge: return "kitchenFridgeLarge";
                case ItemKind.TelevisionAntenna: return "televisionAntenna";
                case ItemKind.TelevisionModern: return "televisionModern";
                case ItemKind.TelevisionVintage: return "televisionVintage";
                case ItemKind.Radio: return "radio";
                case ItemKind.Laptop: return "laptop";
                case ItemKind.Monitor: return "computerScreen";
                case ItemKind.Speaker: return "speakerSmall";
                case ItemKind.BicycleCity: return "BicycleCity";
                case ItemKind.BicycleSport: return "BicycleSport";
                default: return null;
            }
        }

        private static bool TryAttachModel(Transform root, string modelName)
        {
            bool bicycle = modelName.StartsWith("Bicycle", StringComparison.Ordinal);
            GameObject prefab = Resources.Load<GameObject>((bicycle ? "OriginalModels/" : "KenneyFurniture/") + modelName);
            if (prefab == null) return false;
            GameObject model = Instantiate(prefab, root, false);
            AdaptImportedMaterials(model);
            model.name = modelName + " 3D model";
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Destroy(model); return false; }
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            float maxDimension = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (maxDimension < 0.0001f) { Destroy(model); return false; }
            // Normalize in the item's local space. New customers start at 15% scale and grow;
            // world-space bounds alone would make their carried models 6.7x too large after the fade-in.
            model.transform.localScale *= (bicycle ? 1.35f : 0.68f) * root.lossyScale.x / maxDimension;
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            model.transform.position += root.position - bounds.center;
            foreach (Collider collider in model.GetComponentsInChildren<Collider>()) Destroy(collider);
            return true;
        }

        private static void DisplayModel(ShopRuntime shop, string modelName, float offsetX)
        {
            GameObject display = new GameObject("Display " + modelName);
            display.transform.SetParent(shop.building.transform);
            display.transform.position = shop.center + new Vector3(offsetX, 1.98f, 3.58f);
            display.transform.localScale = Vector3.one * 1.15f;
            TryAttachModel(display.transform, modelName);
        }

        private static void PlaceModularBuilding(string resourceName, string label, Vector3 center, Vector3 desiredLocalSize, float yaw, Transform parent)
        {
            PlaceSizedModel("KenneyBuilding/" + resourceName, label, center, desiredLocalSize, yaw, parent);
        }

        private static GameObject PlaceSizedModel(string resourcePath, string label, Vector3 center, Vector3 desiredLocalSize, float yaw, Transform parent, bool uniform = false, float bottomY = float.NaN)
        {
            GameObject prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return null;
            GameObject pivot = new GameObject(label);
            pivot.transform.SetParent(parent);
            pivot.transform.position = center;
            GameObject model = Instantiate(prefab, pivot.transform, false);
            AdaptImportedMaterials(model);
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Destroy(pivot); return null; }
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            Vector3 ratio = new Vector3(desiredLocalSize.x / Mathf.Max(0.01f, bounds.size.x), desiredLocalSize.y / Mathf.Max(0.01f, bounds.size.y), desiredLocalSize.z / Mathf.Max(0.01f, bounds.size.z));
            pivot.transform.localScale = uniform ? Vector3.one * Mathf.Min(ratio.x, Mathf.Min(ratio.y, ratio.z)) : ratio;
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            Vector3 shift = center - bounds.center;
            if (!float.IsNaN(bottomY)) shift.y = bottomY - bounds.min.y;
            model.transform.position += shift;
            pivot.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>()) Destroy(collider);
            return pivot;
        }

        private static void DisplayPhone(ShopRuntime shop, float offsetX, bool pro)
        {
            DisplayPhoneAt(shop.center + new Vector3(offsetX, 1.98f, 3.58f), pro, 1.5f, shop.building.transform);
        }

        // A working phone on display: healthy blue screen instead of the red "broken" one.
        private static void DisplayPhoneAt(Vector3 position, bool pro, float scale, Transform parent)
        {
            GameObject holder = new GameObject("Display phone");
            holder.transform.SetParent(parent);
            holder.transform.position = position;
            holder.transform.localScale = Vector3.one * scale;
            GameObject phone = CreateItem(pro ? ItemKind.PhonePro : ItemKind.Phone, holder.transform, out Renderer screen);
            screen.sharedMaterial = MaterialFor(new Color(0.24f, 0.62f, 0.86f));
            SetBrokenSmoke(phone.transform, false); // display phones are for sale, not waiting for repair
            phone.transform.localPosition = Vector3.zero;
        }

        private static GameObject Part(string name, Transform parent, Vector3 localPosition, Vector3 scale, Color color)
        {
            GameObject part = Cube(name, parent.position + localPosition, scale, color, parent);
            part.transform.localPosition = localPosition;
            return part;
        }

        private static GameObject SpherePart(string name, Transform parent, Vector3 localPosition, Vector3 scale, Color color)
        {
            GameObject part = Sphere(name, parent.position + localPosition, scale, color, parent);
            part.transform.localPosition = localPosition;
            return part;
        }

        private static GameObject Cube(string name, Vector3 position, Vector3 scale, Color color, Transform parent = null)
        {
            if (TryArtSwap(name, position, scale, parent, out GameObject art)) return art;
            if (!SharpBoxes.Contains(name)) return SoftCube(name, position, scale, color, parent);
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            if (parent != null) obj.transform.SetParent(parent);
            obj.transform.position = position; obj.transform.localScale = scale;
            ApplyMaterial(obj, color);
            TuneShadow(obj, scale);
            Destroy(obj.GetComponent<Collider>());
            return obj;
        }

        // Flat ground marks and tiny details do not cast shadows; that keeps the phone's shadow pass light.
        private static void TuneShadow(GameObject obj, Vector3 size)
        {
            if (size.y > 0.05f && Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > 0.18f) return;
            Renderer renderer = obj.GetComponent<Renderer>();
            if (renderer != null) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static GameObject SoftCube(string name, Vector3 position, Vector3 size, Color color, Transform parent = null)
        {
            if (TryArtSwap(name, position, size, parent, out GameObject art)) return art;
            GameObject obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            if (parent != null) obj.transform.SetParent(parent);
            obj.transform.position = position;
            obj.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.RoundedBox(size);
            obj.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
            TuneShadow(obj, size);
            return obj;
        }

        private static GameObject Sphere(string name, Vector3 position, Vector3 scale, Color color, Transform parent = null)
        {
            if (TryArtSwap(name, position, scale, parent, out GameObject art)) return art;
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = name;
            if (parent != null) obj.transform.SetParent(parent);
            obj.transform.position = position; obj.transform.localScale = scale;
            ApplyMaterial(obj, color);
            TuneShadow(obj, scale);
            Destroy(obj.GetComponent<Collider>());
            return obj;
        }

        private static GameObject Cylinder(string name, Vector3 position, Vector3 scale, Color color, Transform parent = null)
        {
            // Unity's cylinder is two units tall, so its real height is twice scale.y.
            if (TryArtSwap(name, position, new Vector3(scale.x, scale.y * 2f, scale.z), parent, out GameObject art)) return art;
            if (ConeParts.Contains(name))
            {
                GameObject coneObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                if (parent != null) coneObject.transform.SetParent(parent);
                coneObject.transform.position = position; coneObject.transform.localScale = scale;
                coneObject.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.Cone();
                coneObject.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
                return coneObject;
            }
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            obj.name = name;
            if (parent != null) obj.transform.SetParent(parent);
            obj.transform.position = position; obj.transform.localScale = scale;
            ApplyMaterial(obj, color);
            TuneShadow(obj, new Vector3(scale.x, scale.y * 2f, scale.z));
            Destroy(obj.GetComponent<Collider>());
            return obj;
        }

        private static GameObject Capsule(string name, Vector3 position, Vector3 scale, Color color, Transform parent = null)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            obj.name = name;
            if (parent != null) obj.transform.SetParent(parent);
            obj.transform.position = position; obj.transform.localScale = scale;
            ApplyMaterial(obj, color);
            Destroy(obj.GetComponent<Collider>());
            return obj;
        }

        private static void ApplyMaterial(GameObject obj, Color color)
        {
            obj.GetComponent<Renderer>().sharedMaterial = MaterialFor(color);
        }

        private static Material MaterialFor(Color color)
        {
            if (prototypeMaterial == null) prototypeMaterial = Resources.Load<Material>("PrototypeMaterial");
            if (prototypeMaterial == null) throw new InvalidOperationException("PrototypeMaterial asset is missing from Resources.");
            Color32 key = color;
            if (!materialCache.TryGetValue(key, out Material instance))
            {
                instance = new Material(prototypeMaterial) { color = color };
                materialCache.Add(key, instance);
            }
            return instance;
        }

        private static void AdaptImportedMaterials(GameObject model)
        {
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new InvalidOperationException("URP Lit shader is missing");
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                Material[] source = renderer.sharedMaterials;
                for (int i = 0; i < source.Length; i++)
                {
                    Material original = source[i];
                    if (original == null || original.shader == lit) continue;
                    if (!importedMaterialCache.TryGetValue(original, out Material converted))
                    {
                        converted = new Material(lit) { name = original.name + " URP" };
                        converted.SetColor("_BaseColor", original.color);
                        if (original.mainTexture != null) converted.SetTexture("_BaseMap", original.mainTexture);
                        importedMaterialCache.Add(original, converted);
                    }
                    source[i] = converted;
                }
                renderer.sharedMaterials = source;
            }
        }

        private static GameObject CreatePerson(string name, Vector3 position, Color shirt, Transform parent, out Transform leftArm, out Transform rightArm, out Transform leftLeg, out Transform rightLeg, int appearanceIndex = -1)
        {
            GameObject root = new GameObject(name);
            if (parent != null) root.transform.SetParent(parent);
            root.transform.position = position;
            // Builders wear a hard hat, so they use the bare-headed workwear models (no police cap or hat under it).
            string[] characters = name == "Repair worker" || name.StartsWith("Builder", StringComparison.Ordinal) ? MiniWorkerNames : MiniCharacterNames;
            int characterIndex = appearanceIndex < 0 ? UnityEngine.Random.Range(0, characters.Length) : appearanceIndex % characters.Length;
            if (name == "Customer")
            {
                if (lastCustomerCharacterIndex >= 0)
                    characterIndex = (lastCustomerCharacterIndex < 6 ? 6 : 0) + UnityEngine.Random.Range(0, 6);
                lastCustomerCharacterIndex = characterIndex;
            }
            string modelName = characters[characterIndex];
            GameObject prefab = Resources.Load<GameObject>("MiniCharacters/" + modelName);
            RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>("MiniCharacters/Worker");
            if (prefab != null && controller != null)
            {
                GameObject model = Instantiate(prefab, root.transform, false);
                AdaptImportedMaterials(model);
                Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    Bounds bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    model.transform.localScale *= 1.8f / Mathf.Max(0.01f, bounds.size.y);
                    bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    model.transform.position += root.transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                    Animator animator = model.GetComponentInChildren<Animator>();
                    if (animator == null) animator = model.AddComponent<Animator>();
                    animator.runtimeAnimatorController = controller;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    animator.Play("Idle", 0, 0f);
                    leftArm = new GameObject("Animation left arm proxy").transform;
                    rightArm = new GameObject("Animation right arm proxy").transform;
                    leftLeg = new GameObject("Animation left leg proxy").transform;
                    rightLeg = new GameObject("Animation right leg proxy").transform;
                    leftArm.SetParent(root.transform, false);
                    rightArm.SetParent(root.transform, false);
                    leftLeg.SetParent(root.transform, false);
                    rightLeg.SetParent(root.transform, false);
                    return root;
                }
                Destroy(model);
            }
            Capsule("Jacket", position + new Vector3(0, 0.91f, 0), new Vector3(0.55f, 0.48f, 0.39f), shirt, root.transform);
            Sphere("Head", position + new Vector3(0, 1.50f, 0), new Vector3(0.48f, 0.52f, 0.45f), new Color(0.95f, 0.76f, 0.59f), root.transform);
            Sphere("Hair cap", position + new Vector3(0, 1.76f, 0.04f), new Vector3(0.49f, 0.22f, 0.43f), Navy, root.transform);
            Cylinder("Hair brim", position + new Vector3(0, 1.75f, -0.15f), new Vector3(0.28f, 0.025f, 0.19f), Navy, root.transform);
            for (int eye = 0; eye < 2; eye++)
                Sphere("Eye", position + new Vector3(eye == 0 ? -0.11f : 0.11f, 1.54f, -0.22f), new Vector3(0.045f, 0.05f, 0.035f), Navy, root.transform);
            Capsule("Apron", position + new Vector3(0, 0.79f, -0.18f), new Vector3(0.37f, 0.28f, 0.08f), Color.Lerp(shirt, Cream, 0.55f), root.transform);
            leftArm = Limb("Left Arm", root.transform, new Vector3(-0.34f, 1.23f, 0), new Vector3(0.19f, 0.64f, 0.2f), shirt);
            rightArm = Limb("Right Arm", root.transform, new Vector3(0.34f, 1.23f, 0), new Vector3(0.19f, 0.64f, 0.2f), shirt);
            leftLeg = Limb("Left Leg", root.transform, new Vector3(-0.16f, 0.57f, 0), new Vector3(0.22f, 0.69f, 0.22f), Navy);
            rightLeg = Limb("Right Leg", root.transform, new Vector3(0.16f, 0.57f, 0), new Vector3(0.22f, 0.69f, 0.22f), Navy);
            Sphere("Left hand", leftArm.position + new Vector3(0, -0.52f, 0), new Vector3(0.2f, 0.2f, 0.2f), new Color(0.95f, 0.76f, 0.59f), leftArm);
            Sphere("Right hand", rightArm.position + new Vector3(0, -0.52f, 0), new Vector3(0.2f, 0.2f, 0.2f), new Color(0.95f, 0.76f, 0.59f), rightArm);
            Sphere("Left shoe", leftLeg.position + new Vector3(0, -0.55f, -0.11f), new Vector3(0.25f, 0.15f, 0.4f), Navy, leftLeg);
            Sphere("Right shoe", rightLeg.position + new Vector3(0, -0.55f, -0.11f), new Vector3(0.25f, 0.15f, 0.4f), Navy, rightLeg);
            return root;
        }

        private static void SetAnimation(Animator animator, string state)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
            if (!current.IsName(state) || current.normalizedTime >= 1f)
                animator.Play(state, 0, 0f);
        }

        private static Transform Limb(string name, Transform root, Vector3 localPivot, Vector3 size, Color color)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(root, false);
            pivot.transform.localPosition = localPivot;
            GameObject mesh = Capsule(name + " mesh", pivot.transform.position, new Vector3(size.x, size.y * 0.5f, size.z), color, pivot.transform);
            mesh.transform.localPosition = new Vector3(0, -size.y * 0.42f, 0);
            return pivot.transform;
        }
    }
}
