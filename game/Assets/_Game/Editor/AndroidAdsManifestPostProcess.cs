using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEngine;

namespace RepairTown.EditorTools
{
    // The Ads SDK's Android provider runs before Unity code. Its app ID must be present
    // in the launcher manifest, including development builds that use Google's test ID.
    public sealed class AndroidAdsManifestPostProcess : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string settingsPath = Path.Combine(Application.dataPath, "GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset");
            if (!File.Exists(settingsPath)) throw new InvalidOperationException("Google Mobile Ads settings are missing.");
            Match appId = Regex.Match(File.ReadAllText(settingsPath), @"(?m)^\s*adMobAndroidAppId:\s*(ca-app-pub-\d+~\d+)\s*$");
            if (!appId.Success) throw new InvalidOperationException("Set a valid Android AdMob app ID before building.");

            string gradleRoot = Directory.Exists(Path.Combine(path, "launcher")) ? path : Directory.GetParent(path).FullName;
            string manifestPath = Path.Combine(gradleRoot, "launcher", "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath)) throw new FileNotFoundException("Android launcher manifest is missing.", manifestPath);

            var xml = new XmlDocument();
            xml.Load(manifestPath);
            var ns = new XmlNamespaceManager(xml.NameTable);
            ns.AddNamespace("android", "http://schemas.android.com/apk/res/android");
            XmlElement application = xml.SelectSingleNode("/manifest/application", ns) as XmlElement;
            if (application == null) throw new InvalidOperationException("Android launcher application element is missing.");
            XmlElement metadata = application.SelectSingleNode("meta-data[@android:name='com.google.android.gms.ads.APPLICATION_ID']", ns) as XmlElement;
            if (metadata == null)
            {
                metadata = xml.CreateElement("meta-data");
                application.AppendChild(metadata);
            }
            metadata.SetAttribute("name", "http://schemas.android.com/apk/res/android", "com.google.android.gms.ads.APPLICATION_ID");
            metadata.SetAttribute("value", "http://schemas.android.com/apk/res/android", appId.Groups[1].Value);
            xml.Save(manifestPath);
            Debug.Log("Android AdMob app ID written to launcher manifest.");
        }
    }
}
