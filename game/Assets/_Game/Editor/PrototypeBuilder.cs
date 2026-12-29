using System;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using RepairTown;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR_WIN
using UnityEditor.Android;
#endif

namespace RepairTown.EditorTools
{
    public static class PrototypeBuilder
    {
        internal const string ScenePath = "Assets/_Game/Scenes/WorkshopPrototype.unity";
        private const string MaterialPath = "Assets/_Game/Resources/PrototypeMaterial.mat";
        internal const string IconPath = "Assets/_Game/Art/RepairTownIcon.png";
        private const string ForegroundIconPath = "Assets/_Game/Art/RepairTownIconForeground.png";
        private const string BackgroundIconPath = "Assets/_Game/Art/RepairTownIconBackground.png";
        private const string CharacterControllerPath = "Assets/_Game/Resources/MiniCharacters/Worker.controller";
        // Store identity: the package name can never change after the first Play Console upload.
        private const string AndroidPackage = "com.taopato.repairtown";
        internal const string ReleaseVersion = "1.0.0";
        private const int ReleaseVersionCode = 100;

        [MenuItem("Repair Town/Create or Update Prototype Scene")]
        public static void CreateOrUpdate()
        {
            EnsureMaterial();
            Directory.CreateDirectory("Assets/_Game/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("Repair Town Game");
            root.AddComponent<RepairTownGame>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Repair Town prototype scene saved: " + ScenePath);
        }

        [MenuItem("Repair Town/Build Windows Test")]
        public static void BuildWindows()
        {
            EnsureScene();
            EnsureCharacterController();
            ApplyIcon(NamedBuildTarget.Standalone);
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Artifacts/Windows"));
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, "RepairTown.exe");
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Windows build failed: " + report.summary.result);
            Debug.Log("Windows build ready: " + path);
        }

        [MenuItem("Repair Town/Build Web Mobile Test")]
        public static void BuildWebMobileTest()
        {
            EnsureScene();
            EnsureCharacterController();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Artifacts/WebMobile"));
            Directory.CreateDirectory(path);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Web mobile build failed: " + report.summary.result);
            Debug.Log("Web mobile test ready: " + path);
        }

        [MenuItem("Repair Town/Build Android Test APK")]
        public static void BuildAndroid()
        {
            BuildAndroidForArchitecture(AndroidArchitecture.ARM64, "RepairTown-" + ReleaseVersion + "-arm64-dev.apk");
        }

        [MenuItem("Repair Town/Build Android Shareable Preview APK")]
        public static void BuildAndroidPreview()
        {
            BuildAndroidForArchitecture(AndroidArchitecture.ARM64, "RepairTown-" + ReleaseVersion + "-arm64-preview.apk", false);
        }

        [MenuItem("Repair Town/Build Android ARMv7 Emulator APK")]
        public static void BuildAndroidArmv7Emulator()
        {
            BuildAndroidForArchitecture(AndroidArchitecture.ARMv7, "RepairTown-" + ReleaseVersion + "-armv7-emulator-dev.apk");
        }

        [MenuItem("Repair Town/Build Android ARMv7 Emulator Preview APK")]
        public static void BuildAndroidArmv7EmulatorPreview()
        {
            BuildAndroidForArchitecture(AndroidArchitecture.ARMv7, "RepairTown-" + ReleaseVersion + "-armv7-emulator-preview.apk", false);
        }

        // Play Store bundle: both ARM ABIs and Unity's default Vulkan/GLES list; needs an upload keystore.
        [MenuItem("Repair Town/Build Android Store Bundle (AAB)")]
        public static void BuildAndroidStoreBundle()
            => BuildSignedAndroidBundle(false);

        [MenuItem("Repair Town/Build Android Closed Test Bundle (AAB)")]
        public static void BuildAndroidClosedTestBundle()
            => BuildSignedAndroidBundle(true);

        private static void BuildSignedAndroidBundle(bool closedTest)
        {
            string storeProblem = MonetizationConfig.StoreReleaseProblem();
            if (storeProblem != null) throw new Exception("Store bundle blocked: " + storeProblem);
            string adsSettings = Path.Combine(Application.dataPath, "GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset");
            if (!HasLiveAdMobAppId(adsSettings, "adMobAndroidAppId"))
                throw new Exception("Store bundle blocked: set the real AdMob app ID in Assets > Google Mobile Ads > Settings.");
            string keystore = Environment.GetEnvironmentVariable("REPAIRTOWN_UPLOAD_KEYSTORE");
            bool useEnvironmentSigning = !string.IsNullOrWhiteSpace(keystore);
            string alias = Environment.GetEnvironmentVariable("REPAIRTOWN_UPLOAD_ALIAS");
            string password = Environment.GetEnvironmentVariable("REPAIRTOWN_UPLOAD_SIGN_PASS");
            if (useEnvironmentSigning && (!File.Exists(keystore) || string.IsNullOrWhiteSpace(alias) || string.IsNullOrEmpty(password)))
                throw new Exception("Android upload signing configuration is incomplete.");
            if (!useEnvironmentSigning && (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrEmpty(PlayerSettings.Android.keystoreName)))
                throw new Exception("Select an upload keystore in Player Settings > Publishing Settings before building the store bundle.");
            ApplyStoreIdentity();
            EnsureScene();
            EnsureCharacterController();
            ApplyIcon(NamedBuildTarget.Android);
#if UNITY_EDITOR_WIN
            ApplyAndroidPlatformIcons();
#endif
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            KeepAndroidUnityLibraries();
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, true);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Artifacts/Android"));
            Directory.CreateDirectory(root);
            int previousVersion = PlayerSettings.Android.bundleVersionCode;
            int buildVersion = Math.Max(previousVersion, closedTest ? 102 : 103);
            string path = Path.Combine(root, "RepairTown-" + PlayerSettings.bundleVersion + "-" + buildVersion + (closedTest ? "-closed-test" : "") + ".aab");
            bool previousBundleSetting = EditorUserBuildSettings.buildAppBundle;
            bool previousUseCustomKeystore = PlayerSettings.Android.useCustomKeystore;
            string previousKeystore = PlayerSettings.Android.keystoreName;
            string previousKeystorePass = PlayerSettings.Android.keystorePass;
            string previousKeyAlias = PlayerSettings.Android.keyaliasName;
            string previousKeyPass = PlayerSettings.Android.keyaliasPass;
            try
            {
                EditorUserBuildSettings.buildAppBundle = true;
                PlayerSettings.Android.bundleVersionCode = buildVersion;
                if (useEnvironmentSigning)
                {
                    PlayerSettings.Android.useCustomKeystore = true;
                    PlayerSettings.Android.keystoreName = keystore;
                    PlayerSettings.Android.keystorePass = password;
                    PlayerSettings.Android.keyaliasName = alias;
                    PlayerSettings.Android.keyaliasPass = password;
                }
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    options = BuildOptions.None,
                    extraScriptingDefines = closedTest ? new[] { "RT_CLOSED_TEST" } : Array.Empty<string>()
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new Exception("Android store bundle failed: " + report.summary.result);
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = previousBundleSetting;
                PlayerSettings.Android.bundleVersionCode = previousVersion;
                if (useEnvironmentSigning)
                {
                    PlayerSettings.Android.useCustomKeystore = previousUseCustomKeystore;
                    PlayerSettings.Android.keystoreName = previousKeystore;
                    PlayerSettings.Android.keystorePass = previousKeystorePass;
                    PlayerSettings.Android.keyaliasName = previousKeyAlias;
                    PlayerSettings.Android.keyaliasPass = previousKeyPass;
                }
            }
            Debug.Log("Android store bundle ready: " + path);
        }

        internal static bool HasLiveAdMobAppId(string settingsPath, string field)
        {
            if (!File.Exists(settingsPath)) return false;
            string pattern = @"(?m)^\s*" + Regex.Escape(field) + @":\s*ca-app-pub-(?!3940256099942544~)[0-9]{16}~[0-9]{10}\s*$";
            return Regex.IsMatch(File.ReadAllText(settingsPath), pattern);
        }

        private static void ApplyStoreIdentity()
        {
            PlayerSettings.companyName = "Taopato";
            PlayerSettings.productName = "Repair Town";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidPackage);
            PlayerSettings.bundleVersion = ReleaseVersion;
            PlayerSettings.Android.bundleVersionCode = Math.Max(PlayerSettings.Android.bundleVersionCode, ReleaseVersionCode);
        }

        private static void BuildAndroidForArchitecture(AndroidArchitecture architecture, string fileName, bool development = true)
        {
            EnsureScene();
            EnsureCharacterController();
            ApplyIcon(NamedBuildTarget.Android);
#if UNITY_EDITOR_WIN
            ApplyAndroidPlatformIcons();
#endif
            PlayerSettings.companyName = "Taopato";
            PlayerSettings.productName = "Repair Town";
            ApplyStoreIdentity();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = architecture;
            KeepAndroidUnityLibraries();
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            Debug.Log("Android graphics APIs: " + string.Join(", ", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android)));
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            EditorUserBuildSettings.buildAppBundle = false;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Artifacts/Android"));
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, fileName);
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.Android,
                options = development ? BuildOptions.Development : BuildOptions.None,
                extraScriptingDefines = new[] { "RT_CLOSED_TEST" }
            };
            bool framePacing = PlayerSettings.Android.optimizedFramePacing;
            try
            {
                // The translated Android preview can abort inside Swappy during its first GLES frame.
                PlayerSettings.Android.optimizedFramePacing = false;
                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded) throw new Exception("Android build failed: " + report.summary.result);
                VerifyAndroidUnityLibrary(path, architecture);
                Debug.Log("Android build ready: " + path);
            }
            finally
            {
                PlayerSettings.Android.optimizedFramePacing = framePacing;
            }
        }

        // Android Resolver can leave an ABI exclusion from the previous build target in the Gradle template.
        // It must never exclude Unity's own libgame.so for either supported phone architecture.
        private static void KeepAndroidUnityLibraries()
        {
            string template = Path.Combine(Application.dataPath, "Plugins/Android/mainTemplate.gradle");
            if (!File.Exists(template)) return;
            string original = File.ReadAllText(template);
            string updated = Regex.Replace(original, @"(?m)^[ \t]*exclude \('/lib/(?:armeabi-v7a|arm64-v8a)/\*' \+ '\*'\)\r?\n", "");
            if (updated != original) File.WriteAllText(template, updated);
        }

        private static void VerifyAndroidUnityLibrary(string apkPath, AndroidArchitecture architecture)
        {
            string abi = architecture == AndroidArchitecture.ARMv7 ? "armeabi-v7a" : "arm64-v8a";
            using (ZipArchive apk = ZipFile.OpenRead(apkPath))
                if (apk.GetEntry("lib/" + abi + "/libgame.so") == null)
                    throw new Exception("Android APK missing Unity native library for " + abi + ": " + apkPath);
        }

        private static void EnsureCharacterController()
        {
            if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharacterControllerPath) != null) return;
            const string source = "Assets/_Game/Resources/MiniCharacters/character-male-a.fbx";
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(source);
            AnimationClip idle = null, walk = null, repair = null;
            foreach (UnityEngine.Object asset in assets)
            {
                if (!(asset is AnimationClip clip) || clip.name.StartsWith("__preview__")) continue;
                string name = clip.name.ToLowerInvariant();
                if (name.Contains("|idle|") || name == "idle") idle = clip;
                else if (name.Contains("|walk|") || name == "walk") walk = clip;
                else if (name.Contains("|interact-left|") || name == "interact-left") repair = clip;
            }
            if (idle == null || walk == null || repair == null)
                throw new Exception("Mini Characters idle/walk/interact-left animation clips are missing.");
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(CharacterControllerPath);
            AnimatorStateMachine states = controller.layers[0].stateMachine;
            AnimatorState idleState = states.AddState("Idle"); idleState.motion = idle;
            AnimatorState walkState = states.AddState("Walk"); walkState.motion = walk;
            AnimatorState repairState = states.AddState("Repair"); repairState.motion = repair;
            states.defaultState = idleState;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("Kenney rigged character animation controller created.");
        }

        [MenuItem("Repair Town/Build iOS Xcode Project (macOS only)")]
        public static void BuildIOSProject()
        {
            if (Application.platform != RuntimePlatform.OSXEditor)
                throw new Exception("iOS/TestFlight requires a macOS Unity Editor, iOS Build Support and Xcode. This Windows machine cannot produce an IPA.");
            string bundleId = Environment.GetEnvironmentVariable("REPAIR_TOWN_IOS_BUNDLE_ID");
            if (string.IsNullOrWhiteSpace(bundleId) || !bundleId.Contains("."))
                throw new Exception("Set REPAIR_TOWN_IOS_BUNDLE_ID to the exact bundle ID registered in App Store Connect.");
            EnsureScene();
            ApplyIcon(NamedBuildTarget.iOS);
            PlayerSettings.companyName = "Taopato";
            PlayerSettings.productName = "Repair Town";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, bundleId);
            PlayerSettings.bundleVersion = ReleaseVersion;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Artifacts/iOS/RepairTown"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("iOS Xcode project build failed: " + report.summary.result);
            Debug.Log("iOS Xcode project ready: " + path + ". Archive, sign and upload with Xcode on macOS.");
        }

        internal static void ApplyIcon(NamedBuildTarget target)
        {
            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) throw new Exception("Missing app icon: " + IconPath);
            int[] sizes = PlayerSettings.GetIconSizes(target, IconKind.Application);
            if (sizes.Length == 0) { Debug.LogWarning("No legacy icon slots for " + target + "; assign platform icons in Player Settings before release."); return; }
            Texture2D[] icons = new Texture2D[sizes.Length];
            for (int i = 0; i < icons.Length; i++) icons[i] = icon;
            PlayerSettings.SetIcons(target, icons, IconKind.Application);
            Debug.Log("App icon assigned to " + target + " (" + icons.Length + " slots).");
        }

#if UNITY_EDITOR_WIN
        private static void ApplyAndroidPlatformIcons()
        {
            EnsureAdaptiveBackground();
            Texture2D foreground = AssetDatabase.LoadAssetAtPath<Texture2D>(ForegroundIconPath);
            Texture2D background = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundIconPath);
            if (foreground == null || background == null) throw new Exception("Android icon layers are missing.");
            PlatformIcon[] adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
            for (int i = 0; i < adaptive.Length; i++) adaptive[i].SetTextures(new[] { background, foreground });
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, adaptive);
            Debug.Log("Android adaptive app icon assigned (" + adaptive.Length + " slots).");
        }

        private static void EnsureAdaptiveBackground()
        {
            if (File.Exists(BackgroundIconPath)) return;
            Texture2D texture = new Texture2D(512, 512, TextureFormat.RGB24, false);
            Color center = new Color(0.23f, 0.71f, 0.69f);
            Color edge = new Color(0.08f, 0.34f, 0.43f);
            for (int y = 0; y < 512; y++)
            for (int x = 0; x < 512; x++)
            {
                float distance = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(256, 256)) / 360f);
                texture.SetPixel(x, y, Color.Lerp(center, edge, distance * distance));
            }
            texture.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(BackgroundIconPath));
            File.WriteAllBytes(BackgroundIconPath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(BackgroundIconPath, ImportAssetOptions.ForceSynchronousImport);
        }
#endif

        internal static void EnsureScene()
        {
            EnsureMaterial();
            if (!File.Exists(ScenePath)) CreateOrUpdate();
        }

        private static void EnsureMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;
            Directory.CreateDirectory("Assets/_Game/Resources");
            Shader shader = Shader.Find("Standard");
            if (shader == null) throw new Exception("Built-in Standard shader was not found in the Editor.");
            Material material = new Material(shader) { name = "Prototype Material" };
            AssetDatabase.CreateAsset(material, MaterialPath);
            AssetDatabase.SaveAssets();
        }
    }
}
