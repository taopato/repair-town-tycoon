using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RepairTown.EditorTools
{
    // Exports the iOS Xcode project on any editor with iOS Build Support (the cloud Linux runner included).
    // A Mac then signs, archives and uploads it to TestFlight (.github/workflows/ios-testflight.yml).
    // Arguments (or the environment variables in brackets):
    //   -iosBundleId (REPAIR_TOWN_IOS_BUNDLE_ID)  bundle ID registered in App Store Connect
    //   -appleTeamId (APPLE_TEAM_ID)              10-character team ID
    //   -iosBuildNumber (REPAIR_TOWN_BUILD_NUMBER) grows with every upload
    //   -iosProfileId (IOS_PROFILE_UUID)          App Store provisioning profile UUID; empty = automatic signing
    public static class IosCiBuild
    {
        public static void Build()
        {
            try
            {
                string bundleId = Arg("-iosBundleId", "REPAIR_TOWN_IOS_BUNDLE_ID");
                string teamId = Arg("-appleTeamId", "APPLE_TEAM_ID");
                string buildNumber = Arg("-iosBuildNumber", "REPAIR_TOWN_BUILD_NUMBER");
                string profileId = Arg("-iosProfileId", "IOS_PROFILE_UUID");
                if (string.IsNullOrWhiteSpace(bundleId) || !bundleId.Contains("."))
                    throw new Exception("iOS bundle ID missing: pass -iosBundleId with the ID registered in App Store Connect.");
                if (string.IsNullOrWhiteSpace(teamId))
                    throw new Exception("Apple team ID missing: pass -appleTeamId.");
                if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                    throw new Exception("iOS Build Support is not installed in this editor.");

                // A store build must not ship Google's test ads (no revenue, policy risk). Internal TestFlight
                // builds made before the AdMob account is ready may pass -allowTestAds or REPAIR_TOWN_ALLOW_TEST_ADS=1.
                bool testAdsAllowed = Array.IndexOf(Environment.GetCommandLineArgs(), "-allowTestAds") >= 0
                    || Environment.GetEnvironmentVariable("REPAIR_TOWN_ALLOW_TEST_ADS") == "1";
                string adProblem = MonetizationConfig.StoreReleaseProblem(true);
                string adsSettings = Path.Combine(Application.dataPath, "GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset");
                if (adProblem == null && (!File.Exists(adsSettings) || File.ReadAllText(adsSettings).Contains("ca-app-pub-3940256099942544~")))
                    adProblem = "set the real AdMob iOS app ID in Assets > Google Mobile Ads > Settings.";
                if (adProblem != null && !testAdsAllowed)
                    throw new Exception("iOS store build blocked: " + adProblem + " For an internal test build pass -allowTestAds.");
                if (adProblem != null) Debug.LogWarning("[iOS] TEST ADS, not for App Store review: " + adProblem);

                PrototypeBuilder.EnsureScene();
                // The default icon fills every iOS slot (app, Spotlight, settings, App Store 1024) that has no own image.
                Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(PrototypeBuilder.IconPath);
                if (icon == null) throw new Exception("Missing app icon: " + PrototypeBuilder.IconPath);
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                PrototypeBuilder.ApplyIcon(NamedBuildTarget.iOS);

                PlayerSettings.companyName = "Taopato";
                PlayerSettings.productName = "Repair Town";
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, bundleId.Trim());
                PlayerSettings.bundleVersion = PrototypeBuilder.ReleaseVersion;
                PlayerSettings.iOS.buildNumber = string.IsNullOrWhiteSpace(buildNumber) ? "1" : buildNumber.Trim();
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
                // Keep Unity's splash: it puts frames on screen while the heavy first scene starts (iOS kills apps
                // that show nothing for too long at launch).
                PlayerSettings.SplashScreen.show = true;
                Unity.Notifications.NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false;
                Unity.Notifications.NotificationSettings.iOSSettings.AddRemoteNotificationCapability = false;
                PlayerSettings.iOS.targetOSVersionString = "15.0";
                PlayerSettings.iOS.appleDeveloperTeamID = teamId.Trim();
                bool manual = !string.IsNullOrWhiteSpace(profileId);
                PlayerSettings.iOS.appleEnableAutomaticSigning = !manual;
                if (manual)
                {
                    // Written into the app target only; Pods and UnityFramework stay unsigned until export.
                    PlayerSettings.iOS.iOSManualProvisioningProfileID = profileId.Trim();
                    PlayerSettings.iOS.iOSManualProvisioningProfileType = ProvisioningProfileType.Distribution;
                }

                string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Artifacts/iOS/RepairTown"));
                if (Directory.Exists(path)) Directory.Delete(path, true);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { PrototypeBuilder.ScenePath },
                    locationPathName = path,
                    target = BuildTarget.iOS,
                    options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded) throw new Exception("iOS Xcode project build failed: " + report.summary.result);
                Debug.Log("[iOS] Xcode projesi hazır: " + path + " (sürüm " + PlayerSettings.bundleVersion + ", yapı " + PlayerSettings.iOS.buildNumber + ")");
            }
            catch (Exception error)
            {
                Debug.LogError("[iOS] " + error.Message);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        private static string Arg(string flag, string environment)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, flag);
            if (index >= 0 && index + 1 < args.Length) return args[index + 1];
            return Environment.GetEnvironmentVariable(environment);
        }
    }
}
