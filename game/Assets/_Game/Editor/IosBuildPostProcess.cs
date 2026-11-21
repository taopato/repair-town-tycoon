#if UNITY_EDITOR
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace RepairTown.EditorTools
{
    // Info.plist entries that App Store Connect and App Review expect on every upload.
    public static class IosBuildPostProcess
    {
        private const string TrackingEnglish = "Your choice decides whether ads in Repair Town can be personalised. The game works the same either way.";
        private const string TrackingTurkish = "Seçimin, Repair Town'daki reklamların sana göre kişiselleştirilip kişiselleştirilmeyeceğini belirler. Oyun her iki durumda da aynı çalışır.";

        [PostProcessBuild(900)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            // The tracking question is asked only when Apple's App Tracking Transparency package is installed (RT_ATT).
            // Absolute path: the export may run with a different working folder.
            string manifest = Path.Combine(UnityEngine.Application.dataPath, "..", "Packages", "manifest.json");
            bool tracking = File.Exists(manifest) && File.ReadAllText(manifest).Contains("\"com.unity.ads.ios-support\"");

            string plistPath = Path.Combine(path, "Info.plist");
            PlistDocument plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            PlistElementDict root = plist.root;
            // The Google Mobile Ads SDK raises an uncaught native NSException during launch
            // when this key is absent. The Unity settings asset alone does not guarantee
            // that the exported app's Info.plist contains it.
            string adsSettings = Path.Combine(UnityEngine.Application.dataPath, "GoogleMobileAds", "Resources", "GoogleMobileAdsSettings.asset");
            if (!File.Exists(adsSettings)) throw new FileNotFoundException("Google Mobile Ads settings are required for the iOS export", adsSettings);
            Match appId = Regex.Match(File.ReadAllText(adsSettings), @"(?m)^\s*adMobIOSAppId:\s*(ca-app-pub-\d+~\d+)\s*$");
            if (!appId.Success) throw new System.InvalidOperationException("Set a valid iOS AdMob app ID in Google Mobile Ads settings before exporting iOS.");
            root.SetString("GADApplicationIdentifier", appId.Groups[1].Value);
            root.SetBoolean("ITSAppUsesNonExemptEncryption", false); // only the system's HTTPS
            root.SetBoolean("UIRequiresFullScreen", true);
            root.SetString("CFBundleDevelopmentRegion", "en");
            PlistElementArray languages = root.CreateArray("CFBundleLocalizations");
            languages.AddString("en");
            languages.AddString("tr");
            if (tracking) root.SetString("NSUserTrackingUsageDescription", TrackingEnglish);
            plist.WriteToFile(plistPath);

            // Turkish text for the system dialogs; a folder reference keeps the tr.lproj folder in the app bundle.
            string turkish = Path.Combine(path, "tr.lproj");
            Directory.CreateDirectory(turkish);
            File.WriteAllText(Path.Combine(turkish, "InfoPlist.strings"),
                tracking ? "\"NSUserTrackingUsageDescription\" = \"" + TrackingTurkish + "\";\n" : "/* Repair Town */\n");
            string projectPath = PBXProject.GetPBXProjectPath(path);
            PBXProject project = new PBXProject();
            project.ReadFromFile(projectPath);
            if (!project.ContainsFileByProjectPath("tr.lproj"))
            {
                string folder = project.AddFolderReference("tr.lproj", "tr.lproj");
                project.AddFileToBuild(project.GetUnityMainTargetGuid(), folder);
            }
            project.WriteToFile(projectPath);
        }
    }
}
#endif
