using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RepairTown
{
    [Serializable]
    public sealed class ShopSave
    {
        public bool unlocked;
        public int stations = 1;
        public int workers = 1;
        public int speedLevel;
        public int queueLevel;
        public int masteryLevel;
        public int[] workerSkills = new int[3];
    }

    [Serializable]
    public sealed class GameSave
    {
        public int version = 13;
        public long coins = 80;
        public int diamonds = 5;
        public long totalEarned;
        public long playSeconds;
        public DailyMissionSave dailyMissions = new DailyMissionSave();
        public string cityName = "";
        public string nickname = "";
        public long lastDailyDiamondUtcTicks;
        public string language = "";
        public ShopSave appliances = new ShopSave { unlocked = true };
        public ShopSave phones = new ShopSave();
        public ShopSave computers = new ShopSave();
        public ShopSave bicycles = new ShopSave();
        public CitySave city = new CitySave();
        public BuildingRenovationSave applianceRenovation = new BuildingRenovationSave();
        public int mission;
        public int applianceJobs;
        public int phoneJobs;
        public int computerJobs;
        public int bicycleJobs;
        public int contractTier;
        public long contractStartJobs;
        public bool soundEnabled = true;
        public long lastSavedUtcTicks;
    }

    public sealed class RepairTownGame : MonoBehaviour
    {
        private const string SaveFileName = "repair-town-v1.json";
        private const int MaxStations = 3;
        private const int MaxWorkers = 5;
        private const int MaxCustomers = 30;
        private const int MaxQueueLevel = 2;
        private const int MaxOfflineSeconds = 7200;
        private const float MoveSpeed = 2.8f;
        private static readonly int[] MissionRewards = { 30, 40, 60, 80, 100, 150, 200 };

        private enum ItemKind { Toaster, Fan, Phone, Laptop, Microwave, Blender, Washer, FridgeSmall, FridgeLarge, TelevisionAntenna, TelevisionModern, TelevisionVintage, Radio, Monitor, PhonePro, BicycleCity, BicycleSport }
        private static readonly ItemKind[] ApplianceItems = { ItemKind.Toaster, ItemKind.Toaster, ItemKind.Fan, ItemKind.Fan, ItemKind.Blender, ItemKind.Microwave, ItemKind.Radio, ItemKind.Washer, ItemKind.FridgeSmall, ItemKind.FridgeLarge, ItemKind.TelevisionAntenna, ItemKind.TelevisionModern, ItemKind.TelevisionVintage };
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
        private static Sprite roundedUiSprite;
        private static int lastCustomerCharacterIndex = -1;
        private static readonly Dictionary<Color32, Material> materialCache = new Dictionary<Color32, Material>();

        private GameSave save;
        private ShopRuntime[] shops;
        private readonly List<Customer> customers = new List<Customer>();
        private readonly Dictionary<string, Text> labels = new Dictionary<string, Text>();
        private readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        private readonly TextMesh[] shopSigns = new TextMesh[4];
        private readonly TextMesh[] resaleSigns = new TextMesh[2];
        private readonly GameObject[] resaleBuildings = new GameObject[2];
        private readonly GameObject[] resaleLots = new GameObject[2];
        private readonly GameObject[,] resaleDetails = new GameObject[2, 3];
        private readonly GameObject[] renovationMarkers = new GameObject[BuildingInvestment.PartCount];
        private readonly Vector3[] renovationMarkerPoints = new Vector3[BuildingInvestment.PartCount];
        private static readonly string[] TurkishShopSigns = { "EV", "TEL", "PC", "BİS" };
        private static readonly string[] EnglishShopSigns = { "HOME", "PHONE", "PC", "BIKE" };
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
        private Text objectiveText;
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
        private float targetCameraX;
        private bool mouseDragging;
        private bool touchDragging;
        private int draggedFingerId = -1;
        private float lastMouseX;
        private Font font;
        private Font headlineFont;
        private Font buttonFont;
        private Font symbolFont;
        private float noticeUntil;
        private int completedJobs;
        private int repairEffectFrames;
        private int successEffectFrames;
        private readonly int[] completedByKind = new int[Enum.GetValues(typeof(ItemKind)).Length];
        private long completedJobIncome;
        private int selectedShop;
        private int selectedResaleStore = -1;
        private int selectedWorker;
        private RenovationPart selectedRenovationPart;
        private Vector2 touchStartPosition;
        private Vector2 mouseStartPosition;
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
        private bool cityTestMode;
        private bool renderCelebrationMode;
        private bool renderRenovationMode;
        private bool renderRenovationCompleteMode;
        private bool investmentTestMode;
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
            public readonly Queue<Customer> queue = new Queue<Customer>();
            public readonly List<Station> stations = new List<Station>();
            public readonly List<Vector3> queuePoints = new List<Vector3>();
            public float arrivalClock;
            public int lostCustomers;
            public float lastQueueNotice;
            public GameObject waitingShelter;
            public GameObject[] helperWorkers;
            public GameObject[] masteryDetails;
            public GameObject[] futureStationMarkers;
        }

        private sealed class Station
        {
            public Vector3 position;
            public GameObject workerBody;
            public Transform workerArm;
            public Animator workerAnimator;
            public Transform itemAnchor;
            public GameObject progressTrack;
            public Transform progressFill;
            public GameObject repairEffect;
            public GameObject[] coinBurst;
            public Renderer[] repairSparks;
            public bool effectSuccess;
            public float successUntil;
            public Customer customer;
            public float remaining;
            public float total;
        }

        private enum CustomerPhase { Arriving, Queued, ToStation, Repairing, Leaving }

        private sealed class Customer
        {
            public GameObject body;
            public Transform carriedItem;
            public Renderer itemStatus;
            public ItemKind itemKind;
            public long reward;
            public float repairSeconds;
            public Transform leftArm;
            public Transform rightArm;
            public Transform leftLeg;
            public Transform rightLeg;
            public Animator animator;
            public Vector3 target;
            public ShopRuntime shop;
            public Station station;
            public CustomerPhase phase;
            public bool paid;
            public float age;
        }

        private void Awake()
        {
            economyMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--economy-test") >= 0;
            phoneSmokeMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--phone-smoke-test") >= 0;
            computerSmokeMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--computer-smoke-test") >= 0;
            saveWriteMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--save-write-test") >= 0;
            saveReadMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--save-read-test") >= 0;
            renderComputerMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-computer-test") >= 0;
            renderSafeAreaMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-safe-area-test") >= 0;
            renderSettingsMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--render-settings-test") >= 0;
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
            renderMode = renderComputerMode || renderSafeAreaMode || renderSettingsMode || renderProfileMode || renderGoalsMode || renderUpgradesMode || renderEndgameMode || renderPortraitMode || renderResaleMode || renderCelebrationMode || renderRenovationMode || renderRenovationCompleteMode || Array.IndexOf(Environment.GetCommandLineArgs(), "--render-test") >= 0;
            missionTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--mission-test") >= 0;
            progressionTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--progression-test") >= 0;
            settingsTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--settings-test") >= 0;
            dailyTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--daily-test") >= 0;
            offlineTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--offline-test") >= 0;
            cityTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--city-test") >= 0;
            investmentTestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "--investment-test") >= 0;
            smokeMode = economyMode || phoneSmokeMode || computerSmokeMode || saveWriteMode || saveReadMode || missionTestMode || progressionTestMode || settingsTestMode || dailyTestMode || offlineTestMode || cityTestMode || investmentTestMode || Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-test") >= 0;
            if (smokeMode) { Time.timeScale = 5f; smokeStartedAt = Time.realtimeSinceStartup; UnityEngine.Random.InitState(12345); }
            symbolFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font = Resources.Load<Font>("Fonts/RepairTownUI-Regular") ?? symbolFont;
            buttonFont = Resources.Load<Font>("Fonts/RepairTownUI-Bold") ?? font;
            headlineFont = Resources.Load<Font>("Fonts/RepairTownUI-ExtraBold") ?? buttonFont;
            soundSource = gameObject.AddComponent<AudioSource>();
            soundSource.playOnAwake = false;
            purchaseSound = CreateTone("purchase", 540f, 740f, 0.15f);
            rewardSound = CreateTone("reward", 620f, 940f, 0.18f);
            Load();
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
            BuildWorld();
            if (!smokeMode && !renderMode) SeedOpeningQueue();
            if (renderComputerMode) { selectedShop = 2; targetCameraX = 22f; gameCamera.transform.position += new Vector3(22f, 0f, 0f); }
            if (renderEndgameMode) { selectedShop = 1; targetCameraX = 11f; gameCamera.transform.position += new Vector3(11f, 0f, 0f); }
            if (renderResaleMode) { selectedResaleStore = 0; targetCameraX = 44f; gameCamera.transform.position += new Vector3(44f, 0f, 0f); }
            BuildInterface();
            RefreshAll();
            if (!smokeMode && !renderMode) StartCoroutine(ShowBrandSplash());
            if (offlineEarned > 0) Notice(T("offlineEarned") + " +" + offlineEarned + " " + T("coins"));
            if (renderSettingsMode) ToggleSettings();
            if (renderProfileMode) { ToggleSettings(); ToggleProfile(); }
            if (renderGoalsMode) ToggleGoalsPanel();
            if (renderUpgradesMode) ToggleUpgrades();
            if (renderCityMode) ToggleCityPanel();
            if (renderRenovationMode || renderRenovationCompleteMode) OpenInvestmentPanel();
        }

        private void Start()
        {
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
            if (!economyMode) return;
            bool initialButtonPassed = buttons["station"].interactable && !buttons["phone"].interactable;
            bool upgradePanelPassed = !upgradesPanel.activeSelf;
            buttons["upgrades"].onClick.Invoke();
            upgradePanelPassed &= upgradesPanel.activeSelf;
            buttons["upgradesClose"].onClick.Invoke();
            upgradePanelPassed &= !upgradesPanel.activeSelf;
            buttons["station"].onClick.Invoke();
            bool stationPassed = save.appliances.stations == 2 && save.coins == 20 && !buttons["station"].interactable;
            save.coins = 100;
            RefreshAll();
            buttons["speed"].onClick.Invoke();
            bool speedPassed = save.appliances.speedLevel == 1 && save.coins == 50;
            save.coins = 90;
            RefreshAll();
            buttons["queue"].onClick.Invoke();
            bool queuePassed = save.appliances.queueLevel == 1 && shops[0].queueLimit == 7 && save.coins == 0;
            save.coins = 250;
            RefreshAll();
            bool unlockButtonPassed = buttons["phone"].interactable;
            buttons["phone"].onClick.Invoke();
            bool unlockPassed = save.phones.unlocked && save.coins == 0 && selectedShop == 1;
            save.phones.stations = 2;
            save.coins = 650;
            RefreshAll();
            bool computerButtonPassed = buttons["phone"].interactable;
            buttons["phone"].onClick.Invoke();
            bool computerPassed = save.computers.unlocked && save.coins == 0 && selectedShop == 2;
            bool cameraPassed = Mathf.Approximately(targetCameraX, 22f);
            buttons["applianceTab"].onClick.Invoke();
            cameraPassed &= selectedShop == 0 && Mathf.Approximately(targetCameraX, 0f);
            buttons["computerTab"].onClick.Invoke();
            cameraPassed &= selectedShop == 2 && Mathf.Approximately(targetCameraX, 22f);
            save.computers.stations = 2;
            save.coins = 5000;
            RefreshAll();
            bool bicycleButtonPassed = buttons["phone"].interactable;
            buttons["phone"].onClick.Invoke();
            bool bicyclePassed = save.bicycles.unlocked && save.coins == 0 && selectedShop == 3;
            cameraPassed &= Mathf.Approximately(targetCameraX, 33f);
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
                buttons["cityStoreOneUpgrade"].onClick.Invoke();
                for (int i = 0; i < 9; i++) buttons["cityStoreOneUpgrade"].onClick.Invoke();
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
            bool contract = CheckMissions() == 80 && save.contractTier == 1 && save.coins == 900;
            bool noDoublePay = CheckMissions() == 0 && save.coins == 900;
            save.applianceJobs = 25;
            bool nextContract = CheckMissions() == 100 && save.contractTier == 2 && save.coins == 1000;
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
            bool sound = !save.soundEnabled;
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
            bool staffBound = oneWorker == firstHour && threeWorkers > oneWorker;
            bool passed = firstHour == 135 && capped == 270 && repeated == 0 && clockBackwards == 0 && staffBound;
            Debug.Log((passed ? "PASS" : "FAIL") + " Unity offline test: hour=" + firstHour + ", capped=" + capped + ", replay=" + repeated + ", clockBackwards=" + clockBackwards + ", staffBound=" + staffBound);
            Application.Quit(passed ? 0 : 1);
        }

        private static long CalculateOfflineReward(GameSave data, DateTime nowUtc)
        {
            if (data.lastSavedUtcTicks <= 0 || data.lastSavedUtcTicks > nowUtc.Ticks) return 0;
            double seconds = Math.Min(MaxOfflineSeconds, (nowUtc.Ticks - data.lastSavedUtcTicks) / (double)TimeSpan.TicksPerSecond);
            ShopSave[] states = { data.appliances, data.phones, data.computers, data.bicycles };
            float[] arrival = { 4f, 6f, 8f, 10f };
            float[] repair = { 12f, 18f, 24f, 30f };
            int[] rewards = { 15, 30, 55, 85 };
            double perSecond = 0;
            for (int i = 0; i < states.Length; i++)
            {
                ShopSave state = states[i];
                if (state == null || !state.unlocked) continue;
                int staffedStations = Math.Min(state.stations, state.workers);
                int helpers = Math.Max(0, state.workers - state.stations);
                double workPerSecond = Math.Min(1d / arrival[i], staffedStations * (1d + state.speedLevel * 0.2d + helpers * 0.08d) / repair[i]);
                perSecond += workPerSecond * (rewards[i] + (long)state.masteryLevel * (i + 1) * 3);
            }
            return (long)Math.Floor(seconds * perSecond * 0.03d);
        }

        private int CheckMissions()
        {
            if (smokeMode && !missionTestMode && !progressionTestMode) return 0;
            int totalReward = 0;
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
                }
            }
            if (totalReward > 0) Notice(T("missionComplete") + " +" + totalReward + " " + T("coins"));
            return totalReward;
        }

        private long TotalSavedJobs() { return (long)save.applianceJobs + save.phoneJobs + save.computerJobs + save.bicycleJobs; }
        private static long ContractGoal(int tier) { return 10L + 5L * tier; }
        private static int ContractReward(int tier) { return 80 + 20 * tier; }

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
                return T("contract") + " " + (save.contractTier + 1) + ": " + Math.Min(done, ContractGoal(save.contractTier)) + "/" + ContractGoal(save.contractTier) + "  +" + ContractReward(save.contractTier) + "  |  " + (save.bicycles.unlocked ? T("chapterSoon") : T("unlockBike"));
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

        private float MissionProgressFraction()
        {
            switch (save.mission)
            {
                case 0: return Mathf.Clamp01(save.applianceJobs / 3f);
                case 1: return Mathf.Clamp01(save.appliances.stations / 2f);
                case 2: return save.phones.unlocked ? 1f : 0f;
                case 3: return Mathf.Clamp01(save.phoneJobs / 5f);
                case 4: return Mathf.Clamp01(save.phones.stations / 2f);
                case 5: return save.computers.unlocked ? 1f : 0f;
                case 6: return Mathf.Clamp01(save.computerJobs / 5f);
                default:
                    return Mathf.Clamp01((TotalSavedJobs() - save.contractStartJobs) / (float)ContractGoal(save.contractTier));
            }
        }

        private IEnumerator RenderTest()
        {
            yield return new WaitForSecondsRealtime(30f);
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
                string path = Path.Combine(folder, renderSettingsMode ? "unity-settings-0.10.6.png" : renderUpgradesMode ? "unity-upgrades-0.10.9.png" : renderRenovationMode ? "unity-renovation-0.10.6.png" : renderPortraitMode ? "unity-portrait-0.11.0.png" : renderGoalsMode ? "unity-goals-0.10.4.png" : renderProfileMode ? "unity-profile-0.10.3.png" : renderEndgameMode ? "unity-endgame-0.9.5.png" : renderSafeAreaMode ? "unity-safe-area-0.9.5.png" : renderComputerMode ? "unity-computer-0.9.5.png" : "unity-offscreen-0.9.5.png");
                File.WriteAllBytes(path, pixels.EncodeToPNG());
                Debug.Log("PASS Unity render test: " + path);
                passed = true;
            }
            catch (Exception error) { Debug.LogError("FAIL Unity render test: " + error); }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = null;
                Destroy(target);
                Destroy(pixels);
            }
            Application.Quit(passed ? 0 : 1);
        }


        private void Update()
        {
            if (Debug.isDebugBuild && Application.isMobilePlatform && Time.realtimeSinceStartup >= nextMobileDiagnostic)
            {
                nextMobileDiagnostic = Time.realtimeSinceStartup + 10f;
                Debug.Log("MOBILE_HEARTBEAT frame=" + Time.frameCount + " timeScale=" + Time.timeScale + " jobs=" + completedJobs + " customers=" + customers.Count);
            }
            UpdateSafeArea();
            if (Time.realtimeSinceStartup >= nextConstructionCheck && BuildingInvestment.IsBuilding(save.applianceRenovation))
            {
                nextConstructionCheck = Time.realtimeSinceStartup + 1f;
                if (BuildingInvestment.TryFinish(save, DateTime.UtcNow))
                {
                    constructionCrew.SetActive(false);
                    PlaySound(rewardSound);
                    Notice(T("renovationComplete"));
                    Save();
                }
                RefreshAll();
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
                if (!shop.state.unlocked) continue;
                shop.arrivalClock += dt;
                float arrivalInterval = shop.index == 0 ? shop.arrivalInterval / BuildingInvestment.ArrivalFactor(save.applianceRenovation) : shop.arrivalInterval;
                if (shop.arrivalClock >= arrivalInterval)
                {
                    shop.arrivalClock = 0f;
                    Spawn(shop);
                }
                UpdateStations(shop, dt);
                AssignStations(shop);
            }
            UpdateCustomers(dt);
            if (!smokeMode)
            {
                resaleClock += dt;
                if (resaleClock >= 20f)
                {
                    resaleClock -= 20f;
                    long income = ResaleIncome(save.city.electronics, 8) + ResaleIncome(save.city.furnishings, 12);
                    if (income > 0) { PlayerProfileStats.CreditCoins(save, income); Save(); RefreshAll(); }
                }
            }
            UpdateCamera(dt);
            if (noticeText != null && Time.time > noticeUntil) noticeText.text = "";
            if (smokeMode && !smokeChecked && Time.realtimeSinceStartup - smokeStartedAt >= 45f)
            {
                smokeChecked = true;
                int appliances = save.applianceJobs;
                int phones = save.phoneJobs;
                int laptops = save.computerJobs;
                HashSet<ItemKind> seenAppliances = new HashSet<ItemKind>();
                foreach (ItemKind kind in ApplianceItems) if (completedByKind[(int)kind] > 0) seenAppliances.Add(kind);
                int distinctAppliances = seenAppliances.Count;
                bool queuesSafe = true;
                foreach (ShopRuntime shop in shops) queuesSafe &= shop.queue.Count <= shop.queueLimit;
                bool passed = completedJobs >= 10 && customers.Count <= MaxCustomers && queuesSafe && shops[0].lostCustomers > 0 && shops[0].lostCustomers < appliances && appliances > 0 && distinctAppliances >= 2;
                passed &= repairEffectFrames > 0 && successEffectFrames > 0;
                passed &= computerSmokeMode ? laptops > 0 && phones > 0 : phoneSmokeMode ? phones > 0 && laptops == 0 : phones == 0 && laptops == 0;
                passed &= completedJobs == appliances + phones + laptops && save.coins == 80 + completedJobIncome;
                Debug.Log((passed ? "PASS" : "FAIL") + " Unity " + (computerSmokeMode ? "computer" : phoneSmokeMode ? "phone" : "gameplay") + " smoke: jobs=" + completedJobs + ", coins=" + save.coins + ", customers=" + customers.Count + ", lost=" + shops[0].lostCustomers + ", queuesSafe=" + queuesSafe + ", applianceVariety=" + distinctAppliances + ", phones=" + phones + ", computers=" + laptops + ", repairFx=" + repairEffectFrames + ", successFx=" + successEffectFrames);
                Application.Quit(passed ? 0 : 1);
            }
        }

        private void SelectShop(int index)
        {
            selectedResaleStore = -1;
            selectedShop = index;
            targetCameraX = index * 11f;
            if (upgradesPanel != null) upgradesPanel.SetActive(false);
            if (investmentPanel != null) investmentPanel.SetActive(false);
            if (workerPanel != null) workerPanel.SetActive(false);
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            RefreshAll();
        }

        private void FocusResaleStore(int index)
        {
            selectedResaleStore = index;
            targetCameraX = 44f + index * 11f;
            RefreshAll();
        }

        private void OnWorldTap(Vector2 screenPosition)
        {
            if (settingsPanel.activeSelf || goalsPanel.activeSelf || upgradesPanel.activeSelf || workerPanel.activeSelf || rewardsPanel.activeSelf || cityPanel.activeSelf || investmentPanel.activeSelf || cityCelebrationPanel.activeSelf) return;
            Ray ray = gameCamera.ScreenPointToRay(screenPosition);
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            if (!ground.Raycast(ray, out float distance)) return;
            Vector3 point = ray.GetPoint(distance);
            foreach (ShopRuntime shop in shops)
            {
                if (Mathf.Abs(point.x - shop.center.x) > 5f || Mathf.Abs(point.z - shop.center.z) > 5f) continue;
                SelectShop(shop.index);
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
                    if (shop.index == next && !UsePortraitLayout) upgradesPanel.SetActive(true);
                    else Notice(T("unlockEarlier"));
                    return;
                }
                for (int i = 0; i < shop.state.stations; i++)
                {
                    Vector3 worker = shop.stations[i].position;
                    if (Vector2.Distance(new Vector2(point.x, point.z), new Vector2(worker.x, worker.z)) > 2f) continue;
                    selectedWorker = Mathf.Min(i, shop.state.workers - 1);
                    workerPanel.SetActive(true);
                    RefreshAll();
                    return;
                }
                if (!UsePortraitLayout) upgradesPanel.SetActive(true);
                return;
            }
            for (int store = 0; store < 2; store++)
            {
                if (Mathf.Abs(point.x - (38.5f + store * 11f)) > 5f || Mathf.Abs(point.z - 1.4f) > 5f) continue;
                FocusResaleStore(store);
                if (!UsePortraitLayout) cityPanel.SetActive(true);
                return;
            }
        }

        private void UpdateCamera(float dt)
        {
            if (gameCamera == null) return;
            if (!smokeMode && Input.touchCount >= 2)
            {
                Touch first = Input.GetTouch(0);
                Touch second = Input.GetTouch(1);
                float previous = Vector2.Distance(first.position - first.deltaPosition, second.position - second.deltaPosition);
                float current = Vector2.Distance(first.position, second.position);
                gameCamera.orthographicSize = Mathf.Clamp(gameCamera.orthographicSize - (current - previous) * 0.012f, 7.8f, 14f);
                touchDragging = false;
                draggedFingerId = -1;
            }
            else if (!smokeMode && Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began && !touchDragging && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject(touch.fingerId)))
                    {
                        touchDragging = true;
                        draggedFingerId = touch.fingerId;
                        touchStartPosition = touch.position;
                    }
                    if (touch.fingerId != draggedFingerId) continue;
                    if (touchDragging && touch.phase == TouchPhase.Moved) PanCamera(touch.deltaPosition.x);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        if (touch.phase == TouchPhase.Ended && Vector2.Distance(touch.position, touchStartPosition) < 25f)
                            OnWorldTap(touch.position);
                        touchDragging = false;
                        draggedFingerId = -1;
                    }
                }
            }
            else if (!smokeMode)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    mouseDragging = EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
                    lastMouseX = Input.mousePosition.x;
                    mouseStartPosition = Input.mousePosition;
                }
                if (mouseDragging && Input.GetMouseButton(0))
                {
                    PanCamera(Input.mousePosition.x - lastMouseX);
                    lastMouseX = Input.mousePosition.x;
                }
                if (Input.GetMouseButtonUp(0))
                {
                    if (mouseDragging && Vector2.Distance(Input.mousePosition, mouseStartPosition) < 25f)
                        OnWorldTap(Input.mousePosition);
                    mouseDragging = false;
                }
                if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
                    gameCamera.orthographicSize = Mathf.Clamp(gameCamera.orthographicSize - Input.mouseScrollDelta.y * 0.65f, 7.8f, 14f);
            }
            Vector3 position = gameCamera.transform.position;
            position.x = Mathf.Lerp(position.x, targetCameraX - (UsePortraitLayout ? 9f : 16.5f), Mathf.Min(1f, dt * 4f));
            gameCamera.transform.position = position;
        }

        private void PanCamera(float deltaPixels)
        {
            if (Screen.width <= 0) return;
            float worldWidth = 2f * gameCamera.orthographicSize * gameCamera.aspect;
            targetCameraX = Mathf.Clamp(targetCameraX - deltaPixels * worldWidth / Screen.width, -2f, 58f);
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
            if (!paused) return;
            if (settingsPanel != null && settingsPanel.activeSelf && cityInput != null && nicknameInput != null) CommitNames();
            DailyMissions.EnsureCurrent(save, DateTime.UtcNow);
            Save();
        }
        private void OnApplicationQuit()
        {
            if (settingsPanel != null && settingsPanel.activeSelf && cityInput != null && nicknameInput != null) CommitNames();
            Save();
        }
        private void OnDestroy()
        {
            foreach (Material material in materialCache.Values) if (material != null) Destroy(material);
            materialCache.Clear();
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
                state.workers = Mathf.Clamp(state.workers, 1, MaxWorkers);
            save.appliances.speedLevel = Mathf.Clamp(save.appliances.speedLevel, 0, 3);
            save.phones.speedLevel = Mathf.Clamp(save.phones.speedLevel, 0, 3);
            save.computers.speedLevel = Mathf.Clamp(save.computers.speedLevel, 0, 3);
            save.bicycles.speedLevel = Mathf.Clamp(save.bicycles.speedLevel, 0, 3);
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
            ClampResaleStore(save.city.electronics);
            ClampResaleStore(save.city.furnishings);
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
                offlineEarned = CalculateOfflineReward(save, DateTime.UtcNow);
                if (offlineEarned > 0) PlayerProfileStats.CreditCoins(save, offlineEarned);
            }
            DailyMissions.EnsureCurrent(save, DateTime.UtcNow);
            Save();
        }

        private void Save()
        {
            if (smokeMode || renderMode) return;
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
            GameSave loaded = ReadOne(path);
            return loaded ?? ReadOne(path + ".bak");
        }

        private static GameSave ReadOne(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                GameSave loaded = JsonUtility.FromJson<GameSave>(File.ReadAllText(path));
                if (loaded == null || loaded.version < 1 || loaded.version > 13 || loaded.appliances == null || loaded.phones == null || loaded.coins < 0) return null;
                if (loaded.computers == null) loaded.computers = new ShopSave();
                if (loaded.bicycles == null) loaded.bicycles = new ShopSave();
                if (loaded.city == null) loaded.city = new CitySave();
                if (!loaded.city.completionRewardClaimed) loaded.city.requirementVersion = CityCompletionService.OldQuarter.requirementVersion;
                if (loaded.applianceRenovation == null) loaded.applianceRenovation = new BuildingRenovationSave();
                BuildingInvestment.Normalize(loaded.applianceRenovation);
                if (loaded.city.electronics == null) loaded.city.electronics = new ResaleStoreSave();
                if (loaded.city.furnishings == null) loaded.city.furnishings = new ResaleStoreSave();
                ClampResaleStore(loaded.city.electronics);
                ClampResaleStore(loaded.city.furnishings);
                if (loaded.version < 4) loaded.soundEnabled = true;
                if (loaded.version < 6 && loaded.mission >= MissionRewards.Length)
                    loaded.contractStartJobs = (long)loaded.applianceJobs + loaded.phoneJobs + loaded.computerJobs;
                if (loaded.version < 7) loaded.diamonds = 5;
                loaded.diamonds = Mathf.Clamp(loaded.diamonds, 0, 1000000);
                EnsureWorkerSkills(loaded.appliances);
                EnsureWorkerSkills(loaded.phones);
                EnsureWorkerSkills(loaded.computers);
                EnsureWorkerSkills(loaded.bicycles);
                if (loaded.version < 13)
                    foreach (ShopSave state in new[] { loaded.appliances, loaded.phones, loaded.computers, loaded.bicycles })
                        state.workers = Mathf.Clamp(state.stations, 1, MaxWorkers);
                foreach (ShopSave state in new[] { loaded.appliances, loaded.phones, loaded.computers, loaded.bicycles })
                    state.workers = Mathf.Clamp(state.workers, 1, MaxWorkers);
                loaded.totalEarned = Math.Max(0, loaded.totalEarned);
                loaded.playSeconds = Math.Max(0, loaded.playSeconds);
                if (loaded.dailyMissions == null) loaded.dailyMissions = new DailyMissionSave();
                loaded.dailyMissions.claimedMask &= 7;
                loaded.version = 13;
                return loaded;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Invalid save at " + path + ": " + error.Message);
                return null;
            }
        }

        private static void EnsureWorkerSkills(ShopSave state)
        {
            if (state.workerSkills == null || state.workerSkills.Length != MaxStations)
                state.workerSkills = new int[MaxStations];
            for (int i = 0; i < state.workerSkills.Length; i++)
                state.workerSkills[i] = Mathf.Clamp(state.workerSkills[i], 0, 5);
        }

        private static void ClampResaleStore(ResaleStoreSave store)
        {
            store.shelves = Mathf.Clamp(store.shelves, 0, 3);
            store.storage = Mathf.Clamp(store.storage, 0, 3);
            store.sales = Mathf.Clamp(store.sales, 0, 3);
        }

        private static void WriteSaveFile(string path, GameSave data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
            if (!File.Exists(path)) { File.Move(temporary, path); return; }
            try { File.Replace(temporary, path, path + ".bak"); }
            catch (PlatformNotSupportedException)
            {
                File.Copy(path, path + ".bak", true);
                File.Copy(temporary, path, true);
                File.Delete(temporary);
            }
        }

        private void BuildWorld()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = Application.isMobilePlatform ? ScreenOrientation.Portrait : ScreenOrientation.LandscapeLeft;
            if (Camera.main == null)
            {
                GameObject cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                gameCamera = cameraObject.AddComponent<Camera>();
                gameCamera.orthographic = true;
                gameCamera.orthographicSize = UsePortraitLayout ? 9.6f : 8.7f;
                gameCamera.backgroundColor = new Color(0.73f, 0.85f, 0.85f);
                cameraObject.transform.position = UsePortraitLayout ? new Vector3(-9f, 17f, -17f) : new Vector3(-16.5f, 22f, -19f);
                cameraObject.transform.LookAt(new Vector3(-5.5f, 0f, UsePortraitLayout ? 0f : 1.7f));
            }
            else gameCamera = Camera.main;
            if (FindAnyObjectByType<Light>() == null)
            {
                GameObject lightObject = new GameObject("Sun");
                Light light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.35f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.48f;
                lightObject.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            }
            RenderSettings.ambientLight = new Color(0.68f, 0.73f, 0.78f);
            // Keep the portrait camera over terrain even at its minimum zoom.
            Cube("Ground", new Vector3(16.5f, -0.22f, 0f), new Vector3(88, 0.4f, 116f), new Color(0.84f, 0.85f, 0.74f));
            Cube("Foreground green", new Vector3(16.5f, 0.005f, -20f), new Vector3(88f, 0.03f, 21f), new Color(0.52f, 0.68f, 0.49f));
            Cube("Roadside verge", new Vector3(16.5f, 0.025f, -10.25f), new Vector3(88f, 0.025f, 1.4f), new Color(0.68f, 0.76f, 0.55f));
            Cube("Neighbourhood park", new Vector3(16.5f, 0.005f, 17f), new Vector3(88f, 0.03f, 16f), new Color(0.52f, 0.68f, 0.49f));
            Cube("Park walking path", new Vector3(16.5f, 0.027f, 15.3f), new Vector3(88f, 0.015f, 1.35f), new Color(0.91f, 0.82f, 0.66f));
            Cube("Street", new Vector3(16.5f, 0.01f, -8.0f), new Vector3(88, 0.07f, 3.3f), Road);
            for (int i = -3; i <= 15; i++) Cube("Street marking", new Vector3(i * 4f, 0.06f, -8.0f), new Vector3(1.8f, 0.03f, 0.07f), Cream);
            Cube("Walkway", new Vector3(16.5f, 0.02f, -4.7f), new Vector3(87, 0.08f, 3.25f), new Color(0.91f, 0.82f, 0.66f));
            for (int i = -10; i < 53; i++)
                Cube("Paving joint", new Vector3(i * 1.4f, 0.067f, -4.7f), new Vector3(0.025f, 0.008f, 3.2f), new Color(0.76f, 0.67f, 0.54f));
            for (int stripe = 0; stripe < 6; stripe++)
                Cube("Workshop pedestrian crossing", new Vector3(-8.7f + stripe * 1.15f, 0.065f, -7.95f), new Vector3(0.58f, 0.012f, 2.8f), Cream);
            shops = new[]
            {
                new ShopRuntime { index=0, titleKey="appliances", center=new Vector3(-5.5f,0,1.4f), color=Coral, arrivalInterval=9.5f, baseRepairSeconds=12f, reward=15, baseQueueLimit=5, queueCosts=new[]{90,220}, stationCosts=new[]{60,140}, speedCosts=new[]{50,100,180}, state=save.appliances },
                new ShopRuntime { index=1, titleKey="phones", center=new Vector3(5.5f,0,1.4f), color=Teal, arrivalInterval=11f, baseRepairSeconds=18f, reward=30, baseQueueLimit=4, queueCosts=new[]{150,300}, unlockCost=250, stationCosts=new[]{120,240}, speedCosts=new[]{80,160,280}, state=save.phones },
                new ShopRuntime { index=2, titleKey="computers", center=new Vector3(16.5f,0,1.4f), color=new Color(0.52f,0.48f,0.77f), arrivalInterval=15f, baseRepairSeconds=24f, reward=55, baseQueueLimit=4, queueCosts=new[]{240,480}, unlockCost=650, stationCosts=new[]{200,380}, speedCosts=new[]{120,240,400}, state=save.computers },
                new ShopRuntime { index=3, titleKey="bicycles", center=new Vector3(27.5f,0,1.4f), color=new Color(0.38f,0.62f,0.42f), arrivalInterval=19f, baseRepairSeconds=30f, reward=85, baseQueueLimit=3, queueCosts=new[]{420,800}, unlockCost=5000, stationCosts=new[]{380,720}, speedCosts=new[]{220,420,700}, state=save.bicycles }
            };
            foreach (ShopRuntime shop in shops) { shop.queueLimit = shop.baseQueueLimit + shop.state.queueLevel * 2; BuildShop(shop); }
            BuildConstructionCrew();
            BuildRenovationMarkers();
            BuildWorkshopForecourt();
            BuildResaleStore(0);
            BuildResaleStore(1);
            for (int i = -2; i <= 6; i++)
            {
                Vector3 p = new Vector3(i * 5.5f, 0.1f, 9f);
                Cylinder("Clay planter", p, new Vector3(0.55f, 0.25f, 0.55f), new Color(0.70f, 0.41f, 0.29f));
                Cylinder("Tree trunk", p + new Vector3(0, 0.86f, 0), new Vector3(0.12f, 0.55f, 0.12f), new Color(0.43f, 0.30f, 0.22f));
                Sphere("Tree crown", p + new Vector3(0, 1.73f, 0), new Vector3(1.06f, 0.70f, 0.96f), new Color(0.23f, 0.53f, 0.36f));
                Sphere("Tree canopy left", p + new Vector3(-0.58f, 1.45f, -0.11f), new Vector3(0.65f, 0.59f, 0.69f), new Color(0.33f, 0.66f, 0.43f));
                Sphere("Tree canopy right", p + new Vector3(0.52f, 1.54f, -0.16f), new Vector3(0.64f, 0.59f, 0.68f), new Color(0.27f, 0.60f, 0.38f));
                Sphere("Tree canopy top", p + new Vector3(-0.06f, 2.16f, -0.04f), new Vector3(0.72f, 0.49f, 0.68f), new Color(0.36f, 0.70f, 0.47f));
                Vector3 garden = p + new Vector3(2.45f, 0f, 2.2f);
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
        }

        private void BuildWorkshopForecourt()
        {
            // The arrival area reads as a working neighbourhood even before the first upgrade.
            Vector3 drop = new Vector3(-9.6f, 0f, -4.65f);
            Cube("Delivery bay painted pad", drop + new Vector3(0, 0.085f, 0), new Vector3(1.8f, 0.012f, 1.45f), new Color(0.34f, 0.68f, 0.66f));
            PlaceSizedModel("KenneyFurniture/cardboardBoxOpen", "Arriving repair parcel", drop + new Vector3(-0.36f, 0.35f, 0.15f), new Vector3(0.65f, 0.55f, 0.55f), -12f, null);
            PlaceSizedModel("KenneyFurniture/cardboardBoxClosed", "Parcel ready for collection", drop + new Vector3(0.42f, 0.26f, -0.22f), new Vector3(0.48f, 0.42f, 0.48f), 15f, null);
            Cylinder("Delivery bay bollard", drop + new Vector3(-1.1f, 0.35f, -0.85f), new Vector3(0.11f, 0.35f, 0.11f), Coral);
            Cylinder("Delivery bay bollard", drop + new Vector3(1.1f, 0.35f, -0.85f), new Vector3(0.11f, 0.35f, 0.11f), Coral);
            Vector3 garden = new Vector3(-1.3f, 0f, -4.55f);
            PlaceSizedModel("KenneyFurniture/pottedPlant", "Forecourt greenery", garden + new Vector3(0, 0.59f, 0), new Vector3(1.0f, 1.15f, 1.0f), 0f, null);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -3.1f : 0.1f;
                PlaceSizedModel("KenneyFurniture/bench", "Neighbourhood waiting bench", new Vector3(x, 0.44f, -4.55f), new Vector3(1.35f, 0.83f, 0.62f), 0f, null);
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
                SetAnimation(builder.GetComponentInChildren<Animator>(), "Repair");
            }
            constructionCrew.SetActive(BuildingInvestment.IsBuilding(save.applianceRenovation));
        }

        private void SeedOpeningQueue()
        {
            ShopRuntime first = shops[0];
            for (int i = 0; i < 2; i++)
            {
                Spawn(first);
                Customer customer = customers[customers.Count - 1];
                customer.body.transform.position = customer.target;
                customer.phase = CustomerPhase.Queued;
            }
        }

        private void BuildResaleStore(int index)
        {
            Vector3 c = new Vector3(38.5f + index * 11f, 0f, 1.4f);
            Color accent = index == 0 ? Teal : new Color(0.73f, 0.52f, 0.31f);
            GameObject building = new GameObject(index == 0 ? "Used electronics store" : "Used furnishings store");
            resaleBuildings[index] = building;
            Transform root = building.transform;
            Cube("Foundation", c + new Vector3(0, 0.02f, 0.9f), new Vector3(9.5f, 0.28f, 7.3f), new Color(0.69f, 0.65f, 0.57f), root);
            Cube("Store floor", c + new Vector3(0, 0.18f, 0.9f), new Vector3(9.2f, 0.08f, 7f), new Color(0.87f, 0.83f, 0.72f), root);
            Cube("Back wall", c + new Vector3(0, 1.6f, 4.4f), new Vector3(9.2f, 3.2f, 0.24f), Color.Lerp(accent, Cream, 0.65f), root);
            Cube("Left low wall", c + new Vector3(-4.45f, 0.72f, 1.6f), new Vector3(0.28f, 1.4f, 5.7f), accent, root);
            Cube("Right low wall", c + new Vector3(4.45f, 0.72f, 1.6f), new Vector3(0.28f, 1.4f, 5.7f), accent, root);
            Cube("Awning", c + new Vector3(0, 3.24f, 3.98f), new Vector3(9.7f, 0.30f, 0.86f), accent, root);
            Cube("Store fascia", c + new Vector3(0, 2.76f, 3.98f), new Vector3(4.7f, 0.55f, 0.16f), Navy, root);
            GameObject sign = new GameObject("Resale store sign", typeof(TextMesh));
            sign.transform.SetParent(root, false);
            sign.transform.position = c + new Vector3(0, 2.76f, 3.83f);
            TextMesh text = sign.GetComponent<TextMesh>();
            text.font = font; text.fontSize = 60; text.characterSize = 0.08f;
            text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center; text.color = Color.white;
            resaleSigns[index] = text;
            PlaceSizedModel("KenneyFurniture/bookcaseOpenLow", "Display shelving", c + new Vector3(-2.7f, 0.98f, 3.75f), new Vector3(2.1f, 1.5f, 0.72f), 0f, root);
            PlaceSizedModel(index == 0 ? "KenneyFurniture/televisionModern" : "KenneyFurniture/lampRoundFloor", "Featured secondhand item", c + new Vector3(1.2f, 0.76f, 2.5f), index == 0 ? new Vector3(1.8f, 1.15f, 0.65f) : new Vector3(0.7f, 1.6f, 0.7f), 0f, root);
            PlaceSizedModel("KenneyFurniture/sideTableDrawers", "Store checkout", c + new Vector3(3.2f, 0.64f, 0.35f), new Vector3(1.25f, 0.9f, 0.85f), 0f, root);
            PlaceSizedModel(index == 0 ? "KenneyFurniture/bookcaseOpenLow" : "KenneyFurniture/bookcaseClosed", "Second display shelving", c + new Vector3(2.8f, 0.98f, 3.75f), new Vector3(2.1f, 1.5f, 0.72f), 0f, root);
            PlaceSizedModel("KenneyFurniture/sideTableDrawers", "Center display table", c + new Vector3(-0.65f, 0.62f, 1.95f), new Vector3(1.45f, 0.85f, 0.9f), 0f, root);
            PlaceSizedModel(index == 0 ? "KenneyFurniture/radio" : "KenneyFurniture/lampRoundFloor", "Center featured item", c + new Vector3(-0.65f, 1.26f, 1.95f), index == 0 ? new Vector3(0.95f, 0.5f, 0.48f) : new Vector3(0.55f, 1.25f, 0.55f), 18f, root);
            PlaceSizedModel(index == 0 ? "KenneyFurniture/televisionVintage" : "KenneyFurniture/sideTableDrawers", "Side featured item", c + new Vector3(2.6f, 0.62f, 1.95f), index == 0 ? new Vector3(1.3f, 0.95f, 0.65f) : new Vector3(1.05f, 0.85f, 0.8f), -10f, root);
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
                PlaceSizedModel(stage == 0 ? "KenneyFurniture/cardboardBoxClosed" : stage == 1 ? "KenneyFurniture/televisionVintage" : "KenneyFurniture/radio", "Resale inventory", c + new Vector3(-1.3f + stage * 1.4f, 0.43f, 0.85f), new Vector3(0.9f, 0.65f, 0.6f), stage * 12f, detail.transform);
            }
            GameObject lot = new GameObject("Locked resale lot");
            resaleLots[index] = lot;
            Cube("Empty store plot", c + new Vector3(0, 0.10f, 0.9f), new Vector3(9.4f, 0.25f, 7.1f), Color.Lerp(accent, Cream, 0.72f), lot.transform);
            Cube("Construction supplies", c + new Vector3(-1.6f, 0.38f, 1.4f), new Vector3(2.7f, 0.54f, 1.3f), new Color(0.62f, 0.47f, 0.31f), lot.transform);
            RefreshResaleStoreVisual(index);
        }

        private void RefreshResaleStoreVisual(int index)
        {
            ResaleStoreSave store = index == 0 ? save.city.electronics : save.city.furnishings;
            if (resaleBuildings[index] == null) return;
            resaleBuildings[index].SetActive(store.unlocked);
            resaleLots[index].SetActive(!store.unlocked);
            for (int stage = 0; stage < 3; stage++) resaleDetails[index, stage].SetActive(store.shelves > stage);
        }

        private void BuildShop(ShopRuntime shop)
        {
            Vector3 c = shop.center;
            shop.building = new GameObject(shop.titleKey + " workshop");
            Color wall = Color.Lerp(shop.color, Cream, 0.48f);
            Color trim = Color.Lerp(shop.color, Color.white, 0.22f);
            SoftCube("Raised foundation", c + new Vector3(0, 0.01f, 0.9f), new Vector3(9.5f, 0.26f, 7.3f), new Color(0.72f, 0.67f, 0.59f), shop.building.transform);
            Cube("Floor", c + new Vector3(0, 0.15f, 0.9f), new Vector3(9.2f, 0.08f, 7f), new Color(0.69f, 0.76f, 0.72f), shop.building.transform);
            bool modularBackWall = shop.index == 0 && Resources.Load<GameObject>("KenneyBuilding/wall-window-wide-square-detailed") != null;
            if (modularBackWall)
            {
                PlaceModularBuilding("wall-window-wide-square-detailed", "Left modular window wall", c + new Vector3(-2.3f, 1.6f, 4.4f), new Vector3(0.32f, 3.2f, 4.6f), 90f, shop.building.transform);
                PlaceModularBuilding("wall-window-wide-square-detailed", "Right modular window wall", c + new Vector3(2.3f, 1.6f, 4.4f), new Vector3(0.32f, 3.2f, 4.6f), 90f, shop.building.transform);
                PlaceModularBuilding("column", "Left facade column", c + new Vector3(-4.5f, 1.6f, 4.36f), new Vector3(0.42f, 3.2f, 0.42f), 0f, shop.building.transform);
                PlaceModularBuilding("column", "Right facade column", c + new Vector3(4.5f, 1.6f, 4.36f), new Vector3(0.42f, 3.2f, 0.42f), 0f, shop.building.transform);
            }
            else if (shop.index == 3)
            {
                for (int rail = 0; rail < 3; rail++)
                    Cube("Open workshop rear rail", c + new Vector3(0, 0.55f + rail * 0.55f, 4.4f), new Vector3(9.2f, 0.08f, 0.10f), Navy, shop.building.transform);
                for (int post = 0; post < 5; post++)
                    Cylinder("Open workshop rear post", c + new Vector3(-4.4f + post * 2.2f, 1.35f, 4.4f), new Vector3(0.07f, 1.35f, 0.07f), Navy, shop.building.transform);
            }
            else Cube("Back wall", c + new Vector3(0, 1.6f, 4.4f), new Vector3(9.2f, 3.2f, 0.32f), wall, shop.building.transform);
            bool modularSideWalls = shop.index == 0 && Resources.Load<GameObject>("KenneyBuilding/wall-low") != null;
            if (modularSideWalls)
            {
                for (int segment = 0; segment < 3; segment++)
                {
                    float z = -0.3f + segment * 1.9f;
                    PlaceSizedModel("KenneyBuilding/wall-low", "Left modular side wall", c + new Vector3(-4.45f, 0.75f, z), new Vector3(1.9f, 1.5f, 0.3f), 90f, shop.building.transform);
                    PlaceSizedModel("KenneyBuilding/wall-low", "Right modular side wall", c + new Vector3(4.45f, 0.75f, z), new Vector3(1.9f, 1.5f, 0.3f), 90f, shop.building.transform);
                }
                PlaceModularBuilding("column", "Left entrance pillar", c + new Vector3(-4.45f, 0.75f, -1.23f), new Vector3(0.4f, 1.5f, 0.4f), 0f, shop.building.transform);
                PlaceModularBuilding("column", "Right entrance pillar", c + new Vector3(4.45f, 0.75f, -1.23f), new Vector3(0.4f, 1.5f, 0.4f), 0f, shop.building.transform);
            }
            else if (shop.index == 3)
            {
                for (int side = 0; side < 2; side++)
                {
                    float x = c.x + (side == 0 ? -4.45f : 4.45f);
                    for (int rail = 0; rail < 2; rail++)
                        Cube("Open side rail", new Vector3(x, 0.6f + rail * 0.65f, c.z + 1.6f), new Vector3(0.1f, 0.08f, 5.7f), Navy, shop.building.transform);
                }
            }
            else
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
                Cube("Bicycle workshop canopy", c + new Vector3(0, 3.13f, 1.4f), new Vector3(9.3f, 0.13f, 6f), new Color(0.36f, 0.60f, 0.50f), shop.building.transform);
            }
            SoftCube("Back plinth", c + new Vector3(0, 0.34f, 4.15f), new Vector3(8.9f, 0.35f, 0.1f), trim, shop.building.transform);
            SoftCube("Back wall accent", c + new Vector3(0, 2.55f, 4.17f), new Vector3(9.2f, 0.12f, 0.08f), Cream, shop.building.transform);
            Cylinder("Warm service area inset", c + new Vector3(0, 0.199f, 1.12f), new Vector3(3.90f, 0.006f, 2.22f), new Color(0.84f, 0.81f, 0.70f), shop.building.transform);
            SoftCube("Entrance welcome mat", c + new Vector3(0, 0.206f, -2.02f), new Vector3(2.35f, 0.022f, 0.68f), Color.Lerp(shop.color, Navy, 0.54f), shop.building.transform);
            for (int window = 0; window < (modularBackWall || shop.index == 3 ? 0 : 2); window++)
            {
                float x = window == 0 ? -2.8f : 2.8f;
                Cube("Display window frame", c + new Vector3(x, 1.88f, 4.19f), new Vector3(1.62f, 1.48f, 0.1f), Navy, shop.building.transform);
                Cube("Display window glass", c + new Vector3(x, 1.88f, 4.1f), new Vector3(1.42f, 1.28f, 0.06f), new Color(0.47f, 0.73f, 0.78f), shop.building.transform);
                Cube("Window reflection", c + new Vector3(x - 0.34f, 1.9f, 4.045f), new Vector3(0.08f, 0.95f, 0.025f), new Color(0.79f, 0.91f, 0.9f), shop.building.transform);
            }
            Color[] signColors = { new Color(1f, 0.87f, 0.42f), Coral, Teal, new Color(0.38f, 0.62f, 0.42f) };
            SoftCube("Shop sign", c + new Vector3(0, 2.8f, 4.02f), new Vector3(3.4f, 0.65f, 0.18f), signColors[shop.index], shop.building.transform);
            Sphere("Left sign fastener", c + new Vector3(-1.49f, 2.8f, 3.91f), new Vector3(0.08f, 0.08f, 0.05f), Cream, shop.building.transform);
            Sphere("Right sign fastener", c + new Vector3(1.49f, 2.8f, 3.91f), new Vector3(0.08f, 0.08f, 0.05f), Cream, shop.building.transform);
            Sphere("Workshop emblem rim", c + new Vector3(-2.13f, 2.8f, 3.95f), new Vector3(0.68f, 0.68f, 0.12f), Navy, shop.building.transform);
            Sphere("Workshop emblem enamel", c + new Vector3(-2.13f, 2.8f, 3.85f), new Vector3(0.53f, 0.53f, 0.08f), shop.color, shop.building.transform);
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
            GameObject signNumber = new GameObject("Shop name", typeof(TextMesh));
            signNumber.transform.SetParent(shop.building.transform, false);
            signNumber.transform.position = c + new Vector3(0, 2.8f, 3.88f);
            TextMesh number = signNumber.GetComponent<TextMesh>();
            number.font = symbolFont;
            number.text = ShopSignText(shop.index);
            number.fontSize = 64;
            number.characterSize = 0.10f;
            number.anchor = TextAnchor.MiddleCenter;
            number.alignment = TextAlignment.Center;
            number.color = shop.index == 0 ? Navy : Color.white;
            shopSigns[shop.index] = number;
            SoftCube("Tool shelf", c + new Vector3(2.9f, 1.55f, 3.85f), new Vector3(2.15f, 0.10f, 0.62f), Navy, shop.building.transform);
            for (int i = 0; i < 3; i++)
                Cube("Spare parts box", c + new Vector3(2.25f + i * 0.62f, 1.82f, 3.85f), new Vector3(0.44f, 0.45f, 0.43f), i == 1 ? Teal : Cream, shop.building.transform);
            SoftCube("Product display shelf", c + new Vector3(0, 1.5f, 3.65f), new Vector3(4.6f, 0.13f, 0.75f), new Color(0.44f, 0.29f, 0.20f), shop.building.transform);
            if (shop.index == 0)
            {
                DisplayModel(shop, "televisionModern", -1.5f);
                DisplayModel(shop, "kitchenMicrowave", 0f);
                DisplayModel(shop, "washer", 1.5f);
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
            Cube("Tool pegboard", c + new Vector3(-2.8f, 1.92f, 4.15f), new Vector3(2.1f, 1.05f, 0.12f), new Color(0.64f, 0.51f, 0.37f), shop.building.transform);
            for (int tool = 0; tool < 4; tool++)
            {
                float x = -3.55f + tool * 0.47f;
                Cylinder("Pegboard tool", c + new Vector3(x, 1.92f, 4.05f), new Vector3(0.055f, 0.26f + tool % 2 * 0.08f, 0.055f), tool % 2 == 0 ? Navy : new Color(0.82f, 0.62f, 0.36f), shop.building.transform);
            }
            SoftCube("Counter body", c + new Vector3(-3.7f, 0.59f, -1.1f), new Vector3(0.72f, 1.18f, 1.1f), new Color(0.60f, 0.41f, 0.31f), shop.building.transform);
            SoftCube("Counter worktop", c + new Vector3(-3.7f, 1.22f, -1.1f), new Vector3(0.88f, 0.12f, 1.28f), new Color(0.89f, 0.64f, 0.43f), shop.building.transform);
            SoftCube("Counter front inset", c + new Vector3(-3.7f, 0.63f, -1.67f), new Vector3(0.51f, 0.72f, 0.035f), Color.Lerp(shop.color, Cream, 0.3f), shop.building.transform);
            PlaceSizedModel("KenneyFurniture/sideTableDrawers", "Service drawer unit", c + new Vector3(3.45f, 0.63f, 0.35f), new Vector3(1.05f, 0.85f, 0.75f), 0f, shop.building.transform);
            PlaceSizedModel("KenneyFurniture/radio", "Radio awaiting repair", c + new Vector3(3.45f, 1.18f, 0.35f), new Vector3(0.55f, 0.35f, 0.35f), 15f, shop.building.transform);
            PlaceSizedModel("KenneyFurniture/computerKeyboard", "Diagnostic keyboard", c + new Vector3(3.45f, 1.11f, -0.05f), new Vector3(0.48f, 0.08f, 0.20f), 0f, shop.building.transform);
            PlaceSizedModel("KenneyFurniture/computerMouse", "Diagnostic mouse", c + new Vector3(3.82f, 1.11f, -0.02f), new Vector3(0.12f, 0.06f, 0.19f), 0f, shop.building.transform);
            PlaceSizedModel("KenneyFurniture/bookcaseOpenLow", "Parts shelves", c + new Vector3(3.42f, 0.95f, 2.65f), new Vector3(1.55f, 1.45f, 0.7f), 0f, shop.building.transform);
            PlaceSizedModel("KenneyFurniture/books", "Repair manuals", c + new Vector3(3.42f, 1.44f, 2.58f), new Vector3(0.54f, 0.30f, 0.32f), 0f, shop.building.transform);
            if (shop.index == 0)
            {
                PlaceSizedModel("KenneyFurniture/lampWall", "Left service wall lamp", c + new Vector3(-3.87f, 2.45f, 4.06f), new Vector3(0.42f, 0.57f, 0.30f), 0f, shop.building.transform);
                PlaceSizedModel("KenneyFurniture/lampWall", "Right service wall lamp", c + new Vector3(3.87f, 2.45f, 4.06f), new Vector3(0.42f, 0.57f, 0.30f), 0f, shop.building.transform);
                PlaceSizedModel("KenneyFurniture/lampRoundTable", "Customer counter light", c + new Vector3(-3.68f, 1.33f, -1.10f), new Vector3(0.36f, 0.56f, 0.36f), 0f, shop.building.transform);
            }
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
            shop.lockedCover.SetActive(!shop.state.unlocked);
            shop.building.SetActive(shop.state.unlocked);
            for (int i = 0; i < shop.baseQueueLimit + MaxQueueLevel * 2; i++)
                shop.queuePoints.Add(c + new Vector3(-3.65f + (i % 5) * 1.35f, 0.15f, -3.15f - (i / 5) * 1.15f));
            for (int i = 0; i < MaxStations; i++)
            {
                Station station = new Station { position = c + new Vector3(-2.7f + i * 2.7f, 0f, 1.45f) };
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
            for (int helper = 0; helper < shop.helperWorkers.Length; helper++)
            {
                Vector3 spot = c + new Vector3(helper == 0 ? 3.5f : -3.5f, 0.08f, -0.9f);
                GameObject assistant = CreatePerson("Workshop assistant", spot, shop.color, shop.building.transform, out _, out _, out _, out _);
                assistant.transform.rotation = Quaternion.Euler(0f, helper == 0 ? 225f : 135f, 0f);
                shop.helperWorkers[helper] = assistant;
            }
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
            Cube("Premium entrance awning", c + new Vector3(0, 3.05f, -1.5f), new Vector3(4.8f, 0.17f, 1.55f), shop.color, shop.masteryDetails[2].transform);
            for (int side = 0; side < 2; side++)
                Cylinder("Premium awning support", c + new Vector3(side == 0 ? -2.1f : 2.1f, 1.58f, -1.65f), new Vector3(0.06f, 1.50f, 0.06f), Navy, shop.masteryDetails[2].transform);
            UpdateMasteryDetails(shop);
            if (shop.index == 0) BuildRenovationVisuals(shop);
        }

        private void BuildRenovationVisuals(ShopRuntime shop)
        {
            Vector3 c = shop.center;
            RenovationVisualController controller = shop.building.AddComponent<RenovationVisualController>();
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

        private void CreateStation(ShopRuntime shop, Station station, int index)
        {
            GameObject stationRoot = new GameObject(shop.titleKey + " station " + (index + 1));
            stationRoot.transform.SetParent(shop.building.transform);
            Vector3 p = station.position;
            bool detailedDesk = shop.index == 0 && Resources.Load<GameObject>("KenneyFurniture/desk") != null;
            if (detailedDesk)
            {
                PlaceSizedModel("KenneyFurniture/desk", "Modular repair desk", p + new Vector3(0, 0.43f, 0), new Vector3(2.15f, 0.86f, 1.16f), 0f, stationRoot.transform);
                SoftCube("Rounded work surface", p + new Vector3(0, 0.87f, 0), new Vector3(2.12f, 0.13f, 1.17f), new Color(0.91f, 0.63f, 0.42f), stationRoot.transform);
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
            }
            Cylinder("Desk lamp base", p + new Vector3(-0.73f, 0.90f, 0.23f), new Vector3(0.15f, 0.035f, 0.15f), Navy, stationRoot.transform);
            Cylinder("Desk lamp arm", p + new Vector3(-0.73f, 1.12f, 0.23f), new Vector3(0.035f, 0.22f, 0.035f), Navy, stationRoot.transform);
            Sphere("Desk lamp shade", p + new Vector3(-0.73f, 1.32f, 0.23f), new Vector3(0.34f, 0.20f, 0.34f), new Color(0.97f, 0.80f, 0.44f), stationRoot.transform);
            station.itemAnchor = new GameObject("Repair item anchor").transform;
            station.itemAnchor.SetParent(stationRoot.transform, false);
            station.itemAnchor.position = p + new Vector3(0, 1.04f, 0);
            station.progressTrack = new GameObject("Repair progress");
            station.progressTrack.transform.SetParent(stationRoot.transform, false);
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
            if (customers.Count >= MaxCustomers || shop.queue.Count >= shop.queueLimit || shop.queue.Count >= shop.queuePoints.Count)
            {
                shop.lostCustomers++;
                if (selectedShop == shop.index && Time.time - shop.lastQueueNotice >= 6f)
                {
                    Notice(T("queueFull") + " (" + shop.lostCustomers + ")");
                    shop.lastQueueNotice = Time.time;
                }
                RefreshAll();
                return;
            }
            Vector3 start = ShopEntrance(shop.index);
            Color shirt = UnityEngine.Random.value > 0.5f ? new Color(0.51f, 0.54f, 0.83f) : new Color(0.95f, 0.68f, 0.31f);
            GameObject person = CreatePerson("Customer", start, shirt, null, out Transform leftArm, out Transform rightArm, out Transform leftLeg, out Transform rightLeg);
            ItemKind itemKind = shop.index == 3 ? (UnityEngine.Random.value < 0.55f ? ItemKind.BicycleCity : ItemKind.BicycleSport) : shop.index == 2 ? (UnityEngine.Random.value < 0.65f ? ItemKind.Laptop : ItemKind.Monitor) : shop.index == 1 ? (UnityEngine.Random.value < 0.65f ? ItemKind.Phone : ItemKind.PhonePro) : ApplianceItems[UnityEngine.Random.Range(0, ApplianceItems.Length)];
            GameObject item = CreateItem(itemKind, person.transform, out Renderer status);
            Customer customer = new Customer { body=person, carriedItem=item.transform, itemStatus=status, itemKind=itemKind, reward=RewardForShop(shop) + ItemBonus(itemKind), repairSeconds=shop.baseRepairSeconds * ItemTimeMultiplier(itemKind), leftArm=leftArm, rightArm=rightArm, leftLeg=leftLeg, rightLeg=rightLeg, animator=person.GetComponentInChildren<Animator>(), shop=shop, phase=CustomerPhase.Arriving };
            customers.Add(customer);
            shop.queue.Enqueue(customer);
            customer.target = shop.queuePoints[shop.queue.Count - 1];
            RefreshAll();
        }

        private static Vector3 ShopEntrance(int index)
        {
            if (index == 0) return new Vector3(-14f, 0.12f, -4.4f);
            if (index == 1) return new Vector3(14f, 0.12f, -4.4f);
            if (index == 2) return new Vector3(25f, 0.12f, -4.4f);
            return new Vector3(38f, 0.12f, -4.4f);
        }

        private void AssignStations(ShopRuntime shop)
        {
            bool changed = false;
            for (int i = 0; i < Mathf.Min(shop.state.stations, shop.state.workers) && shop.queue.Count > 0; i++)
            {
                Station station = shop.stations[i];
                if (station.customer != null) continue;
                Customer customer = shop.queue.Dequeue();
                station.customer = customer;
                customer.station = station;
                customer.phase = CustomerPhase.ToStation;
                customer.target = station.position + new Vector3(0, 0.12f, -1.1f);
                int slot = 0;
                foreach (Customer waiting in shop.queue) waiting.target = shop.queuePoints[slot++];
                changed = true;
            }
            if (changed) RefreshAll();
        }

        private void UpdateStations(ShopRuntime shop, float dt)
        {
            for (int i = 0; i < shop.state.stations; i++)
            {
                Station station = shop.stations[i];
                if (station.workerArm != null) station.workerArm.localRotation = station.customer != null && station.customer.phase == CustomerPhase.Repairing ? Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 30f, 0, 0) : Quaternion.identity;
                SetAnimation(station.workerAnimator, station.customer != null && station.customer.phase == CustomerPhase.Repairing ? "Repair" : "Idle");
                bool repairing = station.customer != null && station.customer.phase == CustomerPhase.Repairing;
                bool visibleEffect = repairing || Time.time < station.successUntil;
                float goldProgress = 1f - (station.successUntil - Time.time) / 1.15f;
                for (int gold = 0; gold < station.coinBurst.Length; gold++)
                {
                    bool showGold = station.effectSuccess && goldProgress >= 0f && goldProgress < 1f;
                    station.coinBurst[gold].SetActive(showGold);
                    if (!showGold) continue;
                    float angle = gold * Mathf.PI * 2f / station.coinBurst.Length;
                    station.coinBurst[gold].transform.position = station.position + new Vector3(Mathf.Cos(angle) * goldProgress * 0.9f, 1.3f + 1.8f * goldProgress - 1.6f * goldProgress * goldProgress, Mathf.Sin(angle) * goldProgress * 0.7f);
                }
                if (repairing) repairEffectFrames++;
                else if (visibleEffect) successEffectFrames++;
                if (station.repairEffect.activeSelf != visibleEffect) station.repairEffect.SetActive(visibleEffect);
                if (visibleEffect)
                {
                    if (repairing && station.effectSuccess)
                    {
                        foreach (Renderer spark in station.repairSparks) spark.sharedMaterial = MaterialFor(new Color(1f, 0.73f, 0.25f));
                        station.effectSuccess = false;
                    }
                    station.repairEffect.transform.Rotate(0f, dt * 240f, 0f);
                    station.repairEffect.transform.localScale = Vector3.one * (0.92f + 0.12f * Mathf.Sin(Time.time * 11f));
                }
                if (station.customer == null || station.customer.phase != CustomerPhase.Repairing) continue;
                station.remaining -= dt;
                float progress = Mathf.Clamp01(1f - station.remaining / station.total);
                station.progressFill.localScale = new Vector3(Mathf.Max(0.08f, 1.32f * progress), 0.09f, 0.16f);
                station.progressFill.localPosition = station.position + new Vector3(-0.66f + 0.66f * progress, 1.56f, -0.02f);
                if (station.remaining > 0) continue;
                Customer customer = station.customer;
                if (!customer.paid)
                {
                    customer.paid = true;
                    long reward = customer.reward;
                    PlayerProfileStats.CreditCoins(save, reward);
                    completedJobIncome += reward;
                    PlaySound(rewardSound);
                    completedJobs++;
                    completedByKind[(int)customer.itemKind]++;
                    if (shop.index == 0) save.applianceJobs++;
                    else if (shop.index == 1) save.phoneJobs++;
                    else if (shop.index == 2) save.computerJobs++;
                    else save.bicycleJobs++;
                    Notice("+" + reward + " " + T("coins"));
                    CheckMissions();
                    Save();
                    RefreshAll();
                }
                customer.carriedItem.SetParent(customer.body.transform, false);
                customer.carriedItem.localPosition = new Vector3(0.4f, 1.05f, 0);
                customer.carriedItem.localRotation = Quaternion.identity;
                customer.carriedItem.localScale = Vector3.one;
                customer.itemStatus.sharedMaterial = MaterialFor(new Color(0.30f, 0.87f, 0.54f));
                foreach (Renderer spark in station.repairSparks) spark.sharedMaterial = MaterialFor(new Color(0.30f, 0.87f, 0.54f));
                station.effectSuccess = true;
                station.successUntil = Time.time + 1.15f;
                station.progressTrack.SetActive(false);
                customer.phase = CustomerPhase.Leaving;
                customer.target = ShopEntrance(shop.index);
                station.customer = null;
            }
        }

        private void UpdateCustomers(float dt)
        {
            for (int i = customers.Count - 1; i >= 0; i--)
            {
                Customer customer = customers[i];
                customer.age += dt;
                bool moving = customer.phase == CustomerPhase.Arriving || customer.phase == CustomerPhase.Queued || customer.phase == CustomerPhase.ToStation || customer.phase == CustomerPhase.Leaving;
                if (moving)
                {
                    Vector3 direction = customer.target - customer.body.transform.position;
                    direction.y = 0;
                    float distance = direction.magnitude;
                    if (distance > 0.04f)
                    {
                        SetAnimation(customer.animator, "Walk");
                        Vector3 move = direction.normalized * Mathf.Min(distance, MoveSpeed * dt);
                        customer.body.transform.position += move;
                        customer.body.transform.rotation = Quaternion.Slerp(customer.body.transform.rotation, Quaternion.LookRotation(direction), Mathf.Min(1, dt * 8));
                        float swing = Mathf.Sin(customer.age * 11f) * 22f;
                        customer.leftLeg.localRotation = Quaternion.Euler(swing, 0, 0);
                        customer.rightLeg.localRotation = Quaternion.Euler(-swing, 0, 0);
                        customer.leftArm.localRotation = Quaternion.Euler(-swing * 0.5f, 0, 0);
                    }
                    else
                    {
                        SetAnimation(customer.animator, "Idle");
                        customer.leftLeg.localRotation = Quaternion.identity;
                        customer.rightLeg.localRotation = Quaternion.identity;
                        customer.leftArm.localRotation = Quaternion.identity;
                        if (customer.phase == CustomerPhase.Arriving) customer.phase = CustomerPhase.Queued;
                        else if (customer.phase == CustomerPhase.ToStation)
                        {
                            customer.phase = CustomerPhase.Repairing;
                            int workerIndex = customer.shop.stations.IndexOf(customer.station);
                            int skill = workerIndex >= 0 && workerIndex < MaxStations ? customer.shop.state.workerSkills[workerIndex] : 0;
                            float renovationSpeed = customer.shop.index == 0 ? BuildingInvestment.RepairFactor(save.applianceRenovation) : 1f;
                            int helpers = Mathf.Max(0, customer.shop.state.workers - customer.shop.state.stations);
                            customer.station.total = customer.repairSeconds / ((1f + customer.shop.state.speedLevel * 0.2f + skill * 0.12f + helpers * 0.08f) * renovationSpeed);
                            customer.station.remaining = customer.station.total;
                            customer.carriedItem.SetParent(customer.station.itemAnchor, false);
                            customer.carriedItem.localPosition = Vector3.zero;
                            customer.carriedItem.localRotation = Quaternion.identity;
                            customer.carriedItem.localScale = Vector3.one * 1.35f;
                            customer.station.progressTrack.SetActive(true);
                        }
                        else if (customer.phase == CustomerPhase.Leaving)
                        {
                            Destroy(customer.body);
                            customers.RemoveAt(i);
                        }
                    }
                }
            }
        }

        private void AddStation()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!shop.state.unlocked) return;
            if (shop.state.stations >= MaxStations) { UpgradeMastery(shop); return; }
            int cost = shop.stationCosts[shop.state.stations - 1];
            if (!Spend(cost)) return;
            shop.state.stations++;
            PlaySound(purchaseSound);
            shop.building.transform.Find(shop.titleKey + " station " + shop.state.stations).gameObject.SetActive(true);
            if (shop.futureStationMarkers != null) shop.futureStationMarkers[shop.state.stations - 2].SetActive(false);
            shop.stations[shop.state.stations - 1].workerBody.SetActive(shop.state.workers >= shop.state.stations);
            RefreshHelperWorkers(shop);
            CheckMissions();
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
            if (!shop.state.unlocked || shop.state.workers >= MaxWorkers) return;
            int cost = shop.state.workers + 1;
            if (save.diamonds < cost) { Notice(T("notEnoughDiamonds")); return; }
            int previous = shop.state.workers;
            save.diamonds -= cost;
            shop.state.workers++;
            if (shop.state.workers <= shop.state.stations)
                shop.stations[shop.state.workers - 1].workerBody.SetActive(true);
            RefreshHelperWorkers(shop);
            if (shop.index == 0)
                BuildingInvestment.AccelerateForHire(save.applianceRenovation, previous, shop.state.workers, DateTime.UtcNow);
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private static long MasteryCost(ShopRuntime shop)
        {
            long level = shop.state.masteryLevel;
            return 180L + shop.index * 120L + level * 120L + 30L * level * level;
        }

        private long RewardForShop(ShopRuntime shop)
        {
            long baseReward = shop.reward + (long)shop.state.masteryLevel * (shop.index + 1) * 3L;
            return shop.index == 0 ? (long)Math.Round(baseReward * BuildingInvestment.RevenueFactor(save.applianceRenovation)) : baseReward;
        }

        private static int ItemBonus(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Blender: return 2;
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

        private static float ItemTimeMultiplier(ItemKind kind)
        {
            return 1f + ItemBonus(kind) / 25f;
        }

        private void UpgradeMastery(ShopRuntime shop)
        {
            if (shop.state.masteryLevel >= 1000000) return;
            if (!Spend(MasteryCost(shop))) return;
            shop.state.masteryLevel++;
            UpdateMasteryDetails(shop);
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void UpgradeSpeed()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!shop.state.unlocked || shop.state.speedLevel >= 3) return;
            if (!Spend(shop.speedCosts[shop.state.speedLevel])) return;
            shop.state.speedLevel++;
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void UpgradeQueue()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!shop.state.unlocked || shop.state.queueLevel >= MaxQueueLevel) return;
            if (!Spend(shop.queueCosts[shop.state.queueLevel])) return;
            shop.state.queueLevel++;
            shop.queueLimit = shop.baseQueueLimit + shop.state.queueLevel * 2;
            if (shop.waitingShelter != null) shop.waitingShelter.SetActive(true);
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void UpgradeWorker()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!shop.state.unlocked || selectedWorker >= Mathf.Min(shop.state.stations, shop.state.workers)) return;
            int level = shop.state.workerSkills[selectedWorker];
            int cost = level + 1;
            if (level >= 5) return;
            if (save.diamonds < cost) { Notice(T("notEnoughDiamonds")); return; }
            save.diamonds -= cost;
            shop.state.workerSkills[selectedWorker]++;
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void TrainWorkerWithCoins()
        {
            ShopRuntime shop = shops[selectedShop];
            if (!shop.state.unlocked || selectedWorker >= Mathf.Min(shop.state.stations, shop.state.workers)) return;
            int level = shop.state.workerSkills[selectedWorker];
            if (level >= 5 || !Spend(150L * (level + 1) * (level + 1))) return;
            shop.state.workerSkills[selectedWorker]++;
            PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void CloseWorkerPanel() { workerPanel.SetActive(false); }

        private void UnlockNextShop()
        {
            if (save.bicycles.unlocked) { Notice(T("chapterSoon")); return; }
            int next = !save.phones.unlocked ? 1 : !save.computers.unlocked ? 2 : 3;
            if (shops[next].state.unlocked) { SelectShop(next); return; }
            if (shops[next - 1].state.stations < 2) { Notice(T("needStation")); return; }
            if (!Spend(shops[next].unlockCost)) return;
            shops[next].state.unlocked = true;
            PlaySound(purchaseSound);
            shops[next].building.SetActive(true);
            shops[next].lockedCover.SetActive(false);
            SelectShop(next);
            int missionReward = CheckMissions();
            Save();
            if (missionReward == 0) Notice(T("shopOpened"));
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

        private void ToggleSound()
        {
            save.soundEnabled = !save.soundEnabled;
            if (save.soundEnabled) PlaySound(purchaseSound);
            Save(); RefreshAll();
        }

        private void ToggleUpgrades()
        {
            if (selectedResaleStore >= 0) { ToggleCityPanel(); return; }
            if (upgradesPanel == null) return;
            if (workerPanel != null) workerPanel.SetActive(false);
            if (rewardsPanel != null) rewardsPanel.SetActive(false);
            if (cityPanel != null) cityPanel.SetActive(false);
            upgradesPanel.SetActive(!upgradesPanel.activeSelf);
            RefreshAll();
        }

        private void PlaySound(AudioClip clip)
        {
            if (!save.soundEnabled || smokeMode || clip == null || soundSource == null) return;
            soundSource.PlayOneShot(clip, 0.25f);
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
            GameObject objectiveCard = new GameObject("Objective card", typeof(RectTransform), typeof(Image));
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
            if (UsePortraitLayout)
            {
                ApplyPortraitLayout(titlePill, playerPill, coinPill, diamondPill, statusPill, objectiveCard);
                // World taps and the upgrade button are the primary actions; the tutorial stays in the settings help.
            }
            BuildBrandSplash();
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
            splashOverlay.SetActive(!smokeMode && !renderMode);
        }

        private IEnumerator ShowBrandSplash()
        {
            CanvasGroup group = splashOverlay.GetComponent<CanvasGroup>();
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
            string[] navKeys = { "mobileMap", "mobileGoals", "mobileWorkers", "mobileRewards" };
            Color[] navColors = { Coral, Teal, new Color(0.38f, 0.58f, 0.77f), new Color(0.77f, 0.59f, 0.27f) };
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
                GameObject symbol = new GameObject("Navigation icon", typeof(RectTransform), typeof(Image));
                symbol.transform.SetParent(badge.transform, false);
                RectTransform symbolRect = symbol.GetComponent<RectTransform>();
                symbolRect.anchorMin = symbolRect.anchorMax = symbolRect.pivot = new Vector2(0.5f, 0.5f);
                symbolRect.anchoredPosition = Vector2.zero;
                symbolRect.sizeDelta = new Vector2(29, 29);
                Image symbolImage = symbol.GetComponent<Image>();
                symbolImage.sprite = MobileIconFactory.Icon(i);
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
            rect.sizeDelta = new Vector2(28f, 28f);
            Image image = icon.GetComponent<Image>();
            image.sprite = MobileIconFactory.Icon(kind);
            image.color = tint;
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
            rect.sizeDelta = new Vector2(680f, 590f);
            Image workerBackground = card.GetComponent<Image>();
            workerBackground.sprite = RoundedUiSprite(); workerBackground.type = Image.Type.Sliced; workerBackground.color = Cream;
            AddModalHeader(card.transform, new Vector2(0f, 238f), new Vector2(650f, 96f));
            ModalLabel("workerTitle", new Vector2(-35, 238), new Vector2(480, 65), 35, Color.white, card.transform);
            MakeButton("workerClose", "×", new Vector2(275, 240), new Vector2(65, 60), CloseWorkerPanel, false, Coral, false, card.transform);
            ModalLabel("workerHint", new Vector2(0, 158), new Vector2(550, 65), 24, Road, card.transform);
            MakeButton("workerHire", "", new Vector2(0, 62), new Vector2(540, 82), HireWorker, false, new Color(0.74f, 0.55f, 0.24f), false, card.transform);
            MakeButton("workerSkill", "", new Vector2(0, -44), new Vector2(540, 76), UpgradeWorker, false, Teal, false, card.transform);
            MakeButton("workerCoinSkill", "", new Vector2(0, -142), new Vector2(540, 76), TrainWorkerWithCoins, false, Coral, false, card.transform);
            StyleUpgradeRow("workerHire", 2, new Color(0.77f, 0.59f, 0.27f));
            StyleUpgradeRow("workerSkill", 5, Teal);
            StyleUpgradeRow("workerCoinSkill", 8, Coral);
            ModalLabel("workerHireHint", new Vector2(0, -233), new Vector2(550, 58), 21, Road, card.transform);
            workerPanel.SetActive(false);
        }

        private void BuildRewardsPanel()
        {
            rewardsPanel = Panel("Rewards backdrop", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.09f, 0.13f, 0.70f));
            GameObject card = new GameObject("Rewards card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(rewardsPanel.transform, false);
            RectTransform rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(730f, 620f);
            Image rewardsBackground = card.GetComponent<Image>();
            rewardsBackground.sprite = RoundedUiSprite(); rewardsBackground.type = Image.Type.Sliced; rewardsBackground.color = Cream;
            AddModalHeader(card.transform, new Vector2(0f, 250f), new Vector2(700f, 92f));
            ModalLabel("rewardsTitle", new Vector2(0, 250), new Vector2(630, 65), 37, Color.white, card.transform);
            ModalLabel("rewardsHint", new Vector2(0, 175), new Vector2(630, 70), 23, Road, card.transform);
            MakeButton("dailyDiamond", "", new Vector2(0, 75), new Vector2(570, 80), () => { rewardsPanel.SetActive(false); SelectShop(0); OpenInvestmentPanel(); }, false, Teal, false, card.transform);
            MakeButton("dailyRewardsLink", "", new Vector2(0, -30), new Vector2(570, 80), ToggleGoalsPanel, false, new Color(0.38f, 0.58f, 0.77f), false, card.transform);
            MakeButton("cityRewardsLink", "", new Vector2(0, -135), new Vector2(570, 80), ToggleCityPanel, false, new Color(0.50f, 0.48f, 0.72f), false, card.transform);
            StyleUpgradeRow("dailyDiamond", 9, Teal);
            StyleUpgradeRow("dailyRewardsLink", 1, new Color(0.38f, 0.58f, 0.77f));
            StyleUpgradeRow("cityRewardsLink", 0, new Color(0.50f, 0.48f, 0.72f));
            MakeButton("rewardsClose", "", new Vector2(0, -245), new Vector2(570, 72), ToggleRewards, false, Coral, false, card.transform);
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
            ModalLabel("nextCity", new Vector2(0, -270), new Vector2(690, 58), 23, Road, card.transform);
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
            SetUiRect(noticeText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(15, -125), new Vector2(580, 48));
            // Some Android system navigation bars overlay the Unity surface without
            // appearing in Screen.safeArea. Keep every bottom action above that bar.
            float bottomInset = Application.platform == RuntimePlatform.Android
                ? Mathf.Max(Screen.safeArea.yMin / scaler.scaleFactor, 120f)
                : Screen.safeArea.yMin / scaler.scaleFactor;
            RectTransform navigationTray = safeRoot.Find("Mobile navigation tray").GetComponent<RectTransform>();
            navigationTray.anchoredPosition = new Vector2(0f, bottomInset);
            SetBottomStatus(statusPill.GetComponent<RectTransform>(), 12, -24, 88 + bottomInset, 100);
            SetBottomStatus(labels["selected"].rectTransform, 27, -365, 145 + bottomInset, 32);
            SetBottomStatus(labels["stats"].rectTransform, 27, -365, 110 + bottomInset, 31);
            for (int i = 0; i < 4; i++)
            {
                string key = new[] { "mobileMap", "mobileGoals", "mobileWorkers", "mobileRewards" }[i];
                RectTransform nav = buttons[key].GetComponent<RectTransform>();
                nav.anchorMin = new Vector2(i * 0.25f, 0f);
                nav.anchorMax = new Vector2((i + 1) * 0.25f, 0f);
                nav.pivot = Vector2.zero;
                nav.anchoredPosition = new Vector2(8f, 12f + bottomInset);
                nav.sizeDelta = new Vector2(-16f, 64f);
            }
            SetUiRect(buttons["mobileInvest"].GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-157, 100 + bottomInset), new Vector2(145, 58));
            SetUiRect(buttons["mobileManage"].GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 100 + bottomInset), new Vector2(137, 58));
            investmentPanel.transform.GetChild(0).GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 12f + bottomInset);
            RectTransform upgradesCard = upgradesPanel.transform.GetChild(0).GetComponent<RectTransform>();
            upgradesCard.sizeDelta = new Vector2(770, 720);
            foreach (string key in new[] { "station", "speed", "queue", "phone" })
                buttons[key].GetComponent<RectTransform>().sizeDelta = new Vector2(680, 82);
            workerPanel.transform.GetChild(0).GetComponent<RectTransform>().sizeDelta = new Vector2(720, 590);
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
            rect.sizeDelta = new Vector2(860f, 720f);
            Image image = card.GetComponent<Image>();
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = Cream;
            GameObject upgradeHeader = new GameObject("Workshop management header", typeof(RectTransform), typeof(Image));
            upgradeHeader.transform.SetParent(card.transform, false);
            RectTransform upgradeHeaderRect = upgradeHeader.GetComponent<RectTransform>();
            upgradeHeaderRect.anchorMin = upgradeHeaderRect.anchorMax = upgradeHeaderRect.pivot = new Vector2(0.5f, 0.5f);
            upgradeHeaderRect.anchoredPosition = new Vector2(0f, 286f); upgradeHeaderRect.sizeDelta = new Vector2(740f, 105f);
            Image upgradeHeaderImage = upgradeHeader.GetComponent<Image>();
            upgradeHeaderImage.sprite = RoundedUiSprite(); upgradeHeaderImage.type = Image.Type.Sliced; upgradeHeaderImage.color = Navy;
            ModalLabel("upgradesTitle", new Vector2(-35, 289), new Vector2(640, 58), 37, Color.white, card.transform);
            MakeButton("upgradesClose", "", new Vector2(320, 289), new Vector2(65, 57), ToggleUpgrades, false, Coral, false, card.transform);
            ModalLabel("upgradeSummary", new Vector2(0, 210), new Vector2(730, 45), 24, Road, card.transform);
            MakeButton("station", "", new Vector2(0, 130), new Vector2(680, 82), AddStation, false, Coral, false, card.transform);
            MakeButton("speed", "", new Vector2(0, 30), new Vector2(680, 82), UpgradeSpeed, false, Teal, false, card.transform);
            MakeButton("queue", "", new Vector2(0, -70), new Vector2(680, 82), UpgradeQueue, false, new Color(0.38f, 0.58f, 0.77f), false, card.transform);
            MakeButton("phone", "", new Vector2(0, -170), new Vector2(680, 82), UnlockNextShop, false, new Color(0.77f, 0.59f, 0.27f), false, card.transform);
            StyleUpgradeRow("station", 4, Coral);
            StyleUpgradeRow("speed", 5, Teal);
            StyleUpgradeRow("queue", 6, new Color(0.38f, 0.58f, 0.77f));
            StyleUpgradeRow("phone", 7, new Color(0.77f, 0.59f, 0.27f));
            ModalLabel("upgradeHint", new Vector2(0, -270), new Vector2(760, 58), 22, Road, card.transform);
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

            GameObject symbol = new GameObject("Upgrade icon", typeof(RectTransform), typeof(Image));
            symbol.transform.SetParent(badge.transform, false);
            RectTransform symbolRect = symbol.GetComponent<RectTransform>();
            symbolRect.anchorMin = symbolRect.anchorMax = symbolRect.pivot = new Vector2(0.5f, 0.5f);
            symbolRect.sizeDelta = new Vector2(39f, 39f);
            Image symbolImage = symbol.GetComponent<Image>();
            symbolImage.sprite = MobileIconFactory.Icon(iconKind);
            symbolImage.color = Color.white;
            symbolImage.raycastTarget = false;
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
            rect.sizeDelta = new Vector2(760f, 760f);
            Image settingsBackground = card.GetComponent<Image>();
            settingsBackground.sprite = RoundedUiSprite(); settingsBackground.type = Image.Type.Sliced; settingsBackground.color = Cream;
            GameObject settingsHeader = new GameObject("Settings header", typeof(RectTransform), typeof(Image));
            settingsHeader.transform.SetParent(card.transform, false);
            RectTransform headerRect = settingsHeader.GetComponent<RectTransform>();
            headerRect.anchorMin = headerRect.anchorMax = headerRect.pivot = new Vector2(0.5f, 0.5f);
            headerRect.anchoredPosition = new Vector2(0, 300); headerRect.sizeDelta = new Vector2(728, 130);
            Image headerImage = settingsHeader.GetComponent<Image>();
            headerImage.sprite = RoundedUiSprite(); headerImage.type = Image.Type.Sliced; headerImage.color = Navy;
            CreateBrandImage(card.transform, new Vector2(-285, 300), new Vector2(100, 100));
            ModalLabel("settingsTitle", new Vector2(50, 322), new Vector2(535, 60), 38, Color.white, card.transform);
            ModalLabel("settingsHint", new Vector2(50, 270), new Vector2(535, 47), 21, Cream, card.transform);
            ModalLabel("cityNameLabel", new Vector2(0, 186), new Vector2(580, 45), 24, Navy, card.transform);
            cityInput = MakeNameInput("City name", new Vector2(0, 127), card.transform);
            ModalLabel("nicknameLabel", new Vector2(0, 56), new Vector2(580, 45), 24, Navy, card.transform);
            nicknameInput = MakeNameInput("Nickname", new Vector2(0, -3), card.transform);
            ModalLabel("settingsLanguageLabel", new Vector2(0, -67), new Vector2(580, 42), 23, Road, card.transform);
            MakeButton("settingsTurkish", "Türkçe", new Vector2(-147, -116), new Vector2(280, 66), () => SetLanguage("tr"), false, Teal, false, card.transform);
            MakeButton("settingsEnglish", "English", new Vector2(147, -116), new Vector2(280, 66), () => SetLanguage("en"), false, Navy, false, card.transform);
            MakeButton("settingsSound", "", new Vector2(0, -205), new Vector2(580, 66), ToggleSound, false, new Color(0.38f, 0.58f, 0.77f), false, card.transform);
            MakeButton("settingsProfile", "", new Vector2(0, -280), new Vector2(580, 66), ToggleProfile, false, new Color(0.50f, 0.48f, 0.72f), false, card.transform);
            StyleUpgradeRow("settingsSound", 10, new Color(0.38f, 0.58f, 0.77f));
            StyleUpgradeRow("settingsProfile", 2, Teal);
            MakeButton("settingsClose", "", new Vector2(0, -342), new Vector2(580, 58), ToggleSettings, false, Coral, false, card.transform);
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
            const int size = 32;
            const float radius = 8f;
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
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            roundedUiSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(9, 9, 9, 9));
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
            image.sprite = RoundedUiSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            Button button = obj.GetComponent<Button>();
            Shadow shadow = obj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.04f, 0.10f, 0.15f, 0.26f);
            shadow.effectDistance = new Vector2(0f, -3f);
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

        private string ShopSignText(int index)
        {
            return (save.language == "tr" ? TurkishShopSigns : EnglishShopSigns)[index];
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

        private void RefreshAll()
        {
            if (labels.Count == 0) return;
            RefreshRenovationMarkers();
            if (CityCompletionService.TryClaimCompletion(save))
            {
                Save();
                cityPanel.SetActive(false);
                upgradesPanel.SetActive(false);
                workerPanel.SetActive(false);
                rewardsPanel.SetActive(false);
                cityCelebrationPanel.SetActive(true);
                cityCelebrationCard.localScale = Vector3.one * 0.72f;
                StartCoroutine(AnimateCityCelebration());
                PlaySound(rewardSound);
            }
            for (int i = 0; i < shopSigns.Length; i++)
                if (shopSigns[i] != null) shopSigns[i].text = ShopSignText(i);
            for (int i = 0; i < resaleSigns.Length; i++)
                if (resaleSigns[i] != null) resaleSigns[i].text = i == 0 ? (save.language == "tr" ? "ELEKTRONİK" : "ELECTRONICS") : (save.language == "tr" ? "EV EŞYASI" : "FURNISHINGS");
            ShopRuntime shop = shops[selectedShop];
            coinText.text = UsePortraitLayout ? save.coins.ToString("N0") : save.coins + " " + T("coins");
            diamondText.text = UsePortraitLayout ? save.diamonds.ToString("N0") : save.diamonds + " " + T("diamonds");
            if (workerCountText != null) workerCountText.text = T("workersShort") + " " + shop.state.workers + "/" + MaxWorkers;
            labels["splashTitle"].text = T("title");
            labels["splashHint"].text = T("splashHint");
            labels["title"].text = string.IsNullOrEmpty(save.cityName) ? T("title") : save.cityName;
            playerText.text = string.IsNullOrEmpty(save.nickname) ? T("defaultPlayer") : save.nickname;
            labels["settings"].text = UsePortraitLayout ? "☰" : T("settingsShort");
            labels["settings"].font = UsePortraitLayout ? symbolFont : buttonFont;
            labels["language"].text = save.language == "tr" ? "TR / EN" : "EN / TR";
            labels["settingsTitle"].text = T("settingsTitle");
            labels["settingsHint"].text = T("settingsHint");
            labels["cityNameLabel"].text = T("cityNameLabel");
            labels["nicknameLabel"].text = T("nicknameLabel");
            labels["rewards"].text = T("rewards");
            CityProgressTracker cityProgress = CityCompletionService.Evaluate(save);
            labels["cityMap"].text = T("cityShort") + " " + cityProgress.percent + "%";
            labels["cityTitle"].text = save.city.completionRewardClaimed ? T("oldQuarterBadge") : T("oldQuarter");
            labels["cityProgress"].text = T("cityProgress") + ": " + cityProgress.percent + "%  (" + cityProgress.completed + "/" + cityProgress.total + ")";
            if (cityProgressImage != null) cityProgressImage.fillAmount = cityProgress.percent / 100f;
            int openWorkshops = (save.appliances.unlocked ? 1 : 0) + (save.phones.unlocked ? 1 : 0) + (save.computers.unlocked ? 1 : 0) + (save.bicycles.unlocked ? 1 : 0);
            int openResaleStores = (save.city.electronics.unlocked ? 1 : 0) + (save.city.furnishings.unlocked ? 1 : 0);
            labels["cityRequirements"].text = T("cityWorkshopCount") + " " + openWorkshops + "/4  •  " + T("cityStoreCount") + " " + openResaleStores + "/2\n" +
                T("cityMainGoals") + " " + Math.Min(save.mission, MissionRewards.Length) + "/7  •  " + T("cityDevelopment") + " " + CityCompletionService.DevelopmentLevel(save) + "/10\n" + T("cityUpgradeReminder");
            labels["cityStoreOne"].text = T("electronicsStore") + "  +" + ResaleIncome(save.city.electronics, 8) + "/20s";
            labels["cityStoreTwo"].text = T("furnishingsStore") + "  +" + ResaleIncome(save.city.furnishings, 12) + "/20s";
            labels["cityStoreOneUpgrade"].text = ResaleUpgradeLabel(save.city.electronics, 0);
            labels["cityStoreTwoUpgrade"].text = ResaleUpgradeLabel(save.city.furnishings, 1);
            buttons["cityStoreOneUpgrade"].interactable = save.computers.unlocked && (!save.city.electronics.unlocked ? save.coins >= 750 : save.city.electronics.shelves < 3 ? save.coins >= 180L * (save.city.electronics.shelves + 1) : save.city.electronics.storage < 3 ? save.coins >= 220L * (save.city.electronics.storage + 1) : save.city.electronics.sales < 3 && save.coins >= 260L * (save.city.electronics.sales + 1));
            buttons["cityStoreTwoUpgrade"].interactable = save.computers.unlocked && (!save.city.furnishings.unlocked ? save.coins >= 1400 : save.city.furnishings.shelves < 3 ? save.coins >= 360L * (save.city.furnishings.shelves + 1) : save.city.furnishings.storage < 3 ? save.coins >= 440L * (save.city.furnishings.storage + 1) : save.city.furnishings.sales < 3 && save.coins >= 520L * (save.city.furnishings.sales + 1));
            labels["cityFinalHint"].text = T("cityFinalHint") + " " + Math.Min(120, TotalSavedJobs()) + "/120";
            labels["cityFinal"].text = save.city.finalContractClaimed ? T("cityFinalDone") : T("cityFinalClaim");
            buttons["cityFinal"].interactable = !save.city.finalContractClaimed && save.mission >= MissionRewards.Length && TotalSavedJobs() >= 120 && save.city.electronics.unlocked && save.city.furnishings.unlocked;
            labels["nextCity"].text = save.city.modernCenterUnlocked ? T("modernCenterSoon") : T("modernCenterLocked");
            labels["cityClose"].text = T("continue");
            labels["celebrationStar"].text = "★";
            labels["celebrationTitle"].text = T("oldQuarterBadge");
            labels["celebrationReward"].text = T("cityCompleted");
            labels["celebrationNext"].text = T("modernCenterSoon");
            labels["celebrationClose"].text = T("continue");
            labels["rewardsTitle"].text = T("rewardsTitle");
            labels["rewardsHint"].text = T("rewardsHint");
            labels["rewardsClose"].text = T("continue");
            labels["dailyDiamond"].text = save.applianceRenovation.level < BuildingInvestment.MaxLevel ? T("renovationRewardLink") : T("renovationRewardClaimed");
            buttons["dailyDiamond"].interactable = save.applianceRenovation.level < BuildingInvestment.MaxLevel;
            labels["dailyRewardsLink"].text = T("dailyRewardsLink");
            labels["cityRewardsLink"].text = T("cityRewardsLink");
            labels["settingsLanguageLabel"].text = T("languageSetting");
            buttons["settingsTurkish"].GetComponent<Image>().color = save.language == "tr" ? Teal : Road;
            buttons["settingsEnglish"].GetComponent<Image>().color = save.language == "en" ? Teal : Road;
            labels["settingsSound"].text = T("soundSetting") + ": " + (save.soundEnabled ? T("on") : T("off"));
            labels["settingsProfile"].text = T("profileOpen");
            labels["settingsClose"].text = T("continue");
            string profileName = string.IsNullOrEmpty(save.nickname) ? T("defaultPlayer") : save.nickname;
            labels["profileTitle"].text = T("profileTitle");
            labels["profileAvatar"].text = profileName.Substring(0, 1).ToUpperInvariant();
            labels["profileName"].text = profileName;
            labels["profileCity"].text = string.IsNullOrEmpty(save.cityName) ? T("title") : save.cityName;
            labels["profileLevel"].text = T("profileLevel") + "\n" + PlayerProfileStats.TownLevel(save);
            labels["profileRepairs"].text = T("profileRepairs") + "\n" + PlayerProfileStats.TotalRepairs(save);
            labels["profileEarnings"].text = T("profileEarnings") + "\n" + save.totalEarned;
            labels["profileTime"].text = T("profileTime") + "\n" + PlayerProfileStats.PlayTime(save.playSeconds, save.language == "tr");
            labels["profileFootnote"].text = T("profileFootnote");
            labels["profileClose"].text = T("continue");
            labels["goalsTitle"].text = T("goalsTitle");
            labels["goalsMain"].text = MissionText();
            labels["goalsCity"].text = T("cityProgress") + ": " + cityProgress.percent + "%";
            for (int i = 0; i < DailyMissions.Count; i++)
            {
                long progress = DailyMissions.Progress(save, i);
                bool claimed = DailyMissions.IsClaimed(save, i);
                labels["dailyGoal" + i].text = T("dailyGoal" + i) + "\n" + progress + "/" + DailyMissions.Goal(i) + "  ·  +" + DailyMissions.CoinRewards[i] + " " + T("coins");
                dailyGoalProgressImages[i].fillAmount = Mathf.Clamp01((float)progress / DailyMissions.Goal(i));
                labels["dailyClaim" + i].text = claimed ? T("dailyTaken") : progress >= DailyMissions.Goal(i) ? T("dailyClaim") : T("dailyWait");
                buttons["dailyClaim" + i].interactable = !claimed && progress >= DailyMissions.Goal(i);
            }
            labels["goalsReset"].text = T("goalsReset");
            labels["goalsClose"].text = T("continue");
            labels["upgrades"].text = T(selectedResaleStore >= 0 ? "storeManage" : "upgrades");
            labels["upgradesTitle"].text = T("upgradesTitle");
            labels["upgradeSummary"].text = T(shop.titleKey) + "  •  " + T("workersShort") + " " + shop.state.workers + "/5  •  " + shop.state.stations + "/3 " + T("stations");
            labels["upgradesClose"].text = "×";
            labels["upgradeHint"].text = T("upgradeHint");
            if (labels.TryGetValue("tapHint", out Text tapHint)) tapHint.text = T("tapHint");
            labels["workerTitle"].text = T("worker") + " " + (selectedWorker + 1);
            int skillLevel = shop.state.workerSkills[selectedWorker];
            labels["workerHint"].text = T("workersShort") + " " + shop.state.workers + "/" + MaxWorkers + "  •  " + T("workerHint") + " " + skillLevel + "/5";
            labels["workerHire"].text = shop.state.workers >= MaxWorkers ? T("workerLimit") : T("hireWorker") + "  " + (shop.state.workers + 1) + " " + T("diamonds");
            buttons["workerHire"].interactable = shop.state.unlocked && shop.state.workers < MaxWorkers && save.diamonds >= shop.state.workers + 1;
            labels["workerHireHint"].text = T("workerHireHint");
            labels["workerSkill"].text = skillLevel >= 5 ? T("max") : T("workerUpgrade") + "  " + (skillLevel + 1) + " " + (save.language == "en" && skillLevel == 0 ? "diamond" : T("diamonds"));
            buttons["workerSkill"].interactable = shop.state.unlocked && selectedWorker < Mathf.Min(shop.state.stations, shop.state.workers) && skillLevel < 5 && save.diamonds >= skillLevel + 1;
            long coinTrainingCost = 150L * (skillLevel + 1) * (skillLevel + 1);
            labels["workerCoinSkill"].text = skillLevel >= 5 ? T("max") : T("workerCoinTraining") + "  " + coinTrainingCost + " " + T("coins");
            buttons["workerCoinSkill"].interactable = shop.state.unlocked && selectedWorker < Mathf.Min(shop.state.stations, shop.state.workers) && skillLevel < 5 && save.coins >= coinTrainingCost;
            labels["applianceTab"].text = T("appliances");
            labels["phoneTab"].text = save.phones.unlocked ? T("phones") : T("phonesLocked");
            labels["computerTab"].text = save.computers.unlocked ? T("computers") : T("computersLocked");
            labels["bicycleTab"].text = save.bicycles.unlocked ? T("bicycles") : T("bicyclesLocked");
            labels["selected"].text = selectedResaleStore >= 0 ? T(selectedResaleStore == 0 ? "electronicsStore" : "furnishingsStore") : T(shop.titleKey) + (UsePortraitLayout && selectedShop == 0 ? "  •  Lv " + save.applianceRenovation.level : "");
            if (selectedResaleStore >= 0)
            {
                ResaleStoreSave selectedStore = selectedResaleStore == 0 ? save.city.electronics : save.city.furnishings;
                labels["stats"].text = T("storeShelves") + " " + selectedStore.shelves + "/3  •  " + T("storeStorage") + " " + selectedStore.storage + "/3  •  " + T("storeSales") + " " + selectedStore.sales + "/3";
            }
            else labels["stats"].text = shop.state.unlocked ? (UsePortraitLayout && selectedShop == 0 ? BuildingInvestment.IsBuilding(save.applianceRenovation) ? T("constructionInProgress") + "  " + TimeSpan.FromSeconds(BuildingInvestment.RemainingSeconds(save.applianceRenovation, DateTime.UtcNow)).ToString(@"mm\:ss") : T("renovationProgress") + " " + BuildingInvestment.TotalInvested(save.applianceRenovation) + "/" + BuildingInvestment.TotalCost : shop.state.stations + "/3 " + T("stations") + "  •  " + (shop.baseRepairSeconds / (1f + 0.2f * shop.state.speedLevel)).ToString("0.0") + "s " + T("repair") + "  •  " + T("queue") + " " + shop.queue.Count + "/" + shop.queueLimit + (shop.lostCustomers > 0 ? "  •  " + T("lost") + " " + shop.lostCustomers : "")) : T("locked");
            long stationCost = shop.state.stations >= MaxStations ? MasteryCost(shop) : shop.stationCosts[shop.state.stations - 1];
            int speedCost = shop.state.speedLevel >= 3 ? 0 : shop.speedCosts[shop.state.speedLevel];
            labels["station"].text = shop.state.stations >= MaxStations ? T("mastery") + " " + (shop.state.masteryLevel + 1) + "  " + stationCost + " " + T("coins") : T("addStation") + "  " + stationCost + " " + T("coins") + "\n" + T("stationBenefit");
            labels["speed"].text = shop.state.speedLevel >= 3 ? T("max") : T("speed") + "  " + speedCost + " " + T("coins") + "\n" + T("speedBenefit");
            int queueCost = shop.state.queueLevel >= MaxQueueLevel ? 0 : shop.queueCosts[shop.state.queueLevel];
            labels["queue"].text = shop.state.queueLevel >= MaxQueueLevel ? T("max") : T("queueUpgrade") + "  " + queueCost + " " + T("coins") + "\n" + T("queueBenefit");
            int next = !save.phones.unlocked ? 1 : !save.computers.unlocked ? 2 : 3;
            labels["phone"].text = save.bicycles.unlocked ? T("chapterSoon") : (next == 1 ? T("unlockPhone") : next == 2 ? T("unlockComputer") : T("unlockBike")) + "  " + shops[next].unlockCost + " " + T("coins") + "\n" + T("newShopBenefit");
            buttons["station"].interactable = shop.state.unlocked && shop.state.masteryLevel < 1000000 && save.coins >= stationCost;
            buttons["speed"].interactable = shop.state.unlocked && shop.state.speedLevel < 3 && save.coins >= speedCost;
            buttons["queue"].interactable = shop.state.unlocked && shop.state.queueLevel < MaxQueueLevel && save.coins >= queueCost;
            buttons["phone"].interactable = save.bicycles.unlocked || (shops[next - 1].state.stations >= 2 && save.coins >= shops[next].unlockCost);
            objectiveText.text = MissionText();
            if (objectiveProgressFill != null) objectiveProgressFill.sizeDelta = new Vector2(471f * MissionProgressFraction(), 4f);
            labels["investmentTitle"].text = T("renovationTitle") + "  " + save.applianceRenovation.level + "/" + BuildingInvestment.MaxLevel;
            labels["constructionStatus"].text = BuildingInvestment.IsBuilding(save.applianceRenovation)
                ? T("constructionInProgress") + "  " + TimeSpan.FromSeconds(BuildingInvestment.RemainingSeconds(save.applianceRenovation, DateTime.UtcNow)).ToString(@"mm\:ss") + "  •  " + save.appliances.workers + " " + T("workersShort")
                : save.applianceRenovation.level >= BuildingInvestment.MaxLevel ? T("renovationComplete") : T("constructionPrepare");
            string[] partKeys = { "renovationFloor", "renovationLighting", "renovationShelves", "renovationWorkbenches", "renovationEquipment", "renovationExterior" };
            for (int i = 0; i < BuildingInvestment.PartCount; i++)
            {
                labels["renovationPart" + i].text = T(partKeys[i]) + "  " + save.applianceRenovation.invested[i] + "/" + BuildingInvestment.Costs[i];
                bool selected = i == (int)selectedRenovationPart;
                buttons["renovationPart" + i].GetComponent<Image>().color = selected ? new Color(1f, 0.90f, 0.79f) : new Color(1f, 0.995f, 0.97f);
                renovationBadgeImages[i].color = selected ? Coral : Teal;
                renovationProgressImages[i].fillAmount = BuildingInvestment.Progress(save.applianceRenovation, (RenovationPart)i);
            }
            int selectedPartIndex = (int)selectedRenovationPart;
            labels["investmentProgress"].text = T(partKeys[selectedPartIndex]) + "  " + save.applianceRenovation.invested[selectedPartIndex] + "/" + BuildingInvestment.Costs[selectedPartIndex] + "  (" + (int)(BuildingInvestment.Progress(save.applianceRenovation, selectedRenovationPart) * 100f) + "%)";
            labels["investmentBenefit"].text = T("renovationBenefit" + selectedPartIndex);
            labels["investSmall"].text = "+50";
            labels["investLarge"].text = "+500";
            labels["investMax"].text = "MAX";
            bool canInvest = save.applianceRenovation.level < BuildingInvestment.MaxLevel && save.applianceRenovation.invested[selectedPartIndex] < BuildingInvestment.Costs[selectedPartIndex] && save.coins > 0;
            buttons["investSmall"].interactable = buttons["investLarge"].interactable = buttons["investMax"].interactable = canInvest;
            if (UsePortraitLayout)
            {
                labels["mobileMap"].text = T("mobileMap");
                labels["mobileGoals"].text = T("mobileGoals");
                labels["mobileWorkers"].text = T("mobileWorkers");
                labels["mobileRewards"].text = T("mobileRewards");
                labels["mobileInvest"].text = T("mobileInvest");
                labels["mobileManage"].text = T("mobileManage");
                SetMobileChromeVisible(!investmentPanel.activeSelf);
            }
        }

        private void SetMobileChromeVisible(bool visible)
        {
            if (mobileStatusPill != null) mobileStatusPill.SetActive(visible);
            labels["selected"].gameObject.SetActive(visible);
            labels["stats"].gameObject.SetActive(visible);
            foreach (string key in new[] { "mobileMap", "mobileGoals", "mobileWorkers", "mobileRewards", "mobileManage" }) buttons[key].gameObject.SetActive(visible);
            buttons["mobileInvest"].gameObject.SetActive(visible && selectedShop == 0 && selectedResaleStore < 0 && save.appliances.unlocked);
        }

        private void Notice(string message)
        {
            if (noticeText == null) return;
            noticeText.text = message;
            noticeUntil = Time.time + 2.2f;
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
                case "workerLimit": return tr ? "Usta sınırı 5/5" : "Crew limit 5/5";
                case "workerHireHint": return tr ? "Yeni usta boş tezgâhta çalışır ve inşaatı hızlandırır." : "Extra crew work at open benches and speed construction.";
                case "constructionPrepare": return tr ? "6 parçayı altınla tamamla; inşaat başlasın." : "Fund all 6 parts with gold to start construction.";
                case "constructionStarted": return tr ? "İnşaat başladı!" : "Construction started!";
                case "constructionInProgress": return tr ? "İnşaat sürüyor" : "Building in progress";
                case "stationBenefit": return tr ? "Daha fazla tamir kapasitesi · usta ayrıca alınır" : "More repair capacity · hire crew separately";
                case "speedBenefit": return tr ? "Her tamir daha çabuk tamamlanır" : "Finish each repair faster";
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
                case "oldQuarterBadge": return tr ? "★ ESKİ ÇARŞI'NIN USTASI ★" : "★ MASTER OF OLD QUARTER ★";
                case "cityProgress": return tr ? "Şehir tamamlama" : "City completion";
                case "cityRequirements": return tr ? "Atölyeler, iki satış mağazası, sonlu geliştirmeler,\nana görevler ve final sözleşmesi tamamlanmalı." : "Finish workshops, both resale stores, finite upgrades,\nmain goals and the final contract.";
                case "cityWorkshopCount": return tr ? "Atölyeler" : "Workshops";
                case "cityStoreCount": return tr ? "Mağazalar" : "Stores";
                case "cityMainGoals": return tr ? "Ana hedefler" : "Main goals";
                case "cityUpgradeReminder": return tr ? "Tüm usta, atölye ve mağaza geliştirmelerini bitir" : "Finish every worker, workshop and store upgrade";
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
                case "cityFinalClaim": return tr ? "Final sözleşmesini teslim et · +1200 jeton +5 elmas" : "Complete final contract · +1200 coins +5 diamonds";
                case "cityFinalDone": return tr ? "Final sözleşmesi tamamlandı" : "Final contract complete";
                case "modernCenterLocked": return tr ? "Modern Merkez · %100 tamamlanınca açılır" : "Modern Center · unlocks at 100%";
                case "modernCenterSoon": return tr ? "Modern Merkez açıldı · yeni bölüm yakında" : "Modern Center unlocked · chapter coming soon";
                case "cityCompleted": return tr ? "Eski Çarşı'nın Ustası! +2500 jeton +20 elmas" : "Master of Old Quarter! +2500 coins +20 diamonds";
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
                case "workerUpgrade": return tr ? "Ustayı geliştir" : "Upgrade worker";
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
                case "settingsHint": return tr ? "Mahalleni büyüt, ustaları geliştir, kuyruğu yönet." : "Grow your town, upgrade workers, manage the queue.";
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
                case "dailyGoal2": return tr ? "300 jeton kazan" : "Earn 300 coins";
                case "dailyClaim": return tr ? "AL" : "CLAIM";
                case "dailyTaken": return tr ? "ALINDI" : "CLAIMED";
                case "dailyWait": return tr ? "BEKLE" : "WAIT";
                case "dailyClaimedNotice": return tr ? "Günlük ödül alındı" : "Daily reward claimed";
                case "dailyAllClaimed": return tr ? "Günlük hedefler tamam! +1 elmas" : "Daily goals complete! +1 diamond";
                case "goalsReset": return tr ? "Her gün UTC 00:00'da yenilenir. Üçünü bitir: +1 elmas." : "Resets daily at 00:00 UTC. Complete all three: +1 diamond.";
                case "languageSetting": return tr ? "Dil" : "Language";
                case "soundSetting": return tr ? "Ses efektleri" : "Sound effects";
                case "on": return tr ? "Açık" : "On";
                case "off": return tr ? "Kapalı" : "Off";
                case "continue": return tr ? "OYUNA DÖN" : "BACK TO GAME";
                case "lost": return tr ? "kaçan" : "lost";
                case "queueFull": return tr ? "Kuyruk dolu, müşteri gitti" : "Queue full, customer left";
                case "locked": return tr ? "Dükkan kilitli" : "Shop locked";
                case "max": return tr ? "En yüksek seviye" : "Max level";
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
                case "notEnough": return tr ? "Yeterli jeton yok" : "Not enough coins";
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
            if (!string.IsNullOrEmpty(modelName) && TryAttachModel(root.transform, modelName))
            {
                status = SpherePart("Repair indicator", root.transform, new Vector3(0, 0.34f, -0.1f), new Vector3(0.10f, 0.10f, 0.10f), new Color(0.94f, 0.33f, 0.27f)).GetComponent<Renderer>();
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
            else
            {
                Part("Laptop keyboard base", root.transform, new Vector3(0, -0.12f, -0.12f), new Vector3(0.62f, 0.055f, 0.43f), casing);
                Part("Keyboard", root.transform, new Vector3(0, -0.085f, -0.13f), new Vector3(0.46f, 0.012f, 0.25f), new Color(0.43f, 0.47f, 0.54f));
                Part("Screen bezel", root.transform, new Vector3(0, 0.10f, 0.12f), new Vector3(0.62f, 0.44f, 0.045f), casing);
                status = Part("Broken laptop display", root.transform, new Vector3(0, 0.10f, 0.09f), new Vector3(0.53f, 0.35f, 0.014f), broken).GetComponent<Renderer>();
                Part("Trackpad", root.transform, new Vector3(0, -0.077f, -0.30f), new Vector3(0.14f, 0.008f, 0.08f), Cream);
            }
            return root;
        }

        private static string ModelName(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Toaster: return "toaster";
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
            model.name = modelName + " 3D model";
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Destroy(model); return false; }
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            float maxDimension = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (maxDimension < 0.0001f) { Destroy(model); return false; }
            model.transform.localScale *= (bicycle ? 1.35f : 0.68f) / maxDimension;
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

        private static void PlaceSizedModel(string resourcePath, string label, Vector3 center, Vector3 desiredLocalSize, float yaw, Transform parent)
        {
            GameObject prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return;
            GameObject pivot = new GameObject(label);
            pivot.transform.SetParent(parent);
            pivot.transform.position = center;
            GameObject model = Instantiate(prefab, pivot.transform, false);
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Destroy(pivot); return; }
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            pivot.transform.localScale = new Vector3(desiredLocalSize.x / Mathf.Max(0.01f, bounds.size.x), desiredLocalSize.y / Mathf.Max(0.01f, bounds.size.y), desiredLocalSize.z / Mathf.Max(0.01f, bounds.size.z));
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            model.transform.position += center - bounds.center;
            pivot.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>()) Destroy(collider);
        }

        private static void DisplayPhone(ShopRuntime shop, float offsetX, bool pro)
        {
            GameObject holder = new GameObject("Display phone");
            holder.transform.SetParent(shop.building.transform);
            holder.transform.position = shop.center + new Vector3(offsetX, 1.98f, 3.58f);
            holder.transform.localScale = Vector3.one * 1.5f;
            GameObject phone = CreateItem(pro ? ItemKind.PhonePro : ItemKind.Phone, holder.transform, out _);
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
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            if (parent != null) obj.transform.SetParent(parent);
            obj.transform.position = position; obj.transform.localScale = scale;
            ApplyMaterial(obj, color);
            Destroy(obj.GetComponent<Collider>());
            return obj;
        }

        private static GameObject SoftCube(string name, Vector3 position, Vector3 size, Color color, Transform parent = null)
        {
            GameObject obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            if (parent != null) obj.transform.SetParent(parent);
            obj.transform.position = position;
            obj.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.RoundedBox(size);
            obj.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
            return obj;
        }

        private static GameObject Sphere(string name, Vector3 position, Vector3 scale, Color color, Transform parent = null)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = name;
            if (parent != null) obj.transform.SetParent(parent);
            obj.transform.position = position; obj.transform.localScale = scale;
            ApplyMaterial(obj, color);
            Destroy(obj.GetComponent<Collider>());
            return obj;
        }

        private static GameObject Cylinder(string name, Vector3 position, Vector3 scale, Color color, Transform parent = null)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            obj.name = name;
            if (parent != null) obj.transform.SetParent(parent);
            obj.transform.position = position; obj.transform.localScale = scale;
            ApplyMaterial(obj, color);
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

        private static GameObject CreatePerson(string name, Vector3 position, Color shirt, Transform parent, out Transform leftArm, out Transform rightArm, out Transform leftLeg, out Transform rightLeg, int appearanceIndex = -1)
        {
            GameObject root = new GameObject(name);
            if (parent != null) root.transform.SetParent(parent);
            root.transform.position = position;
            string[] characters = name == "Repair worker" ? MiniWorkerNames : MiniCharacterNames;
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
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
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
