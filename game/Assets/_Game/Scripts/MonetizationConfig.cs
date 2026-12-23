using System.Runtime.InteropServices;
using UnityEngine;

namespace RepairTown
{
    // Store and ad identifiers. Fill the empty values in before the store release;
    // development builds always use Google's public test ad units.
    public static class MonetizationConfig
    {
        public const string AndroidRewardedId = "ca-app-pub-2540161740534897/5781120221";
        public const string IosRewardedId = "ca-app-pub-2540161740534897/9072819353";
        public const string PrivacyPolicyUrl = "https://control.takosware.com/repairtown/api/privacy";

        private const string TestAndroidRewarded = "ca-app-pub-3940256099942544/5224354917";
        private const string TestIosRewarded = "ca-app-pub-3940256099942544/1712485313";

        public static string RewardedUnitId { get { return Pick(AndroidRewardedId, IosRewardedId, TestAndroidRewarded, TestIosRewarded); } }

        // Null when the store build for this platform may be made (Android bundle or iOS Xcode project).
        public static string StoreReleaseProblem(bool ios = false)
        {
            string id = ios ? IosRewardedId : AndroidRewardedId;
            string field = ios ? "IosRewardedId" : "AndroidRewardedId";
            if (string.IsNullOrEmpty(id))
                return "fill " + field + " in MonetizationConfig.cs with your AdMob rewarded ad unit ID.";
            if (id.Contains("3940256099942544"))
                return "MonetizationConfig still uses Google's test ad units.";
            if (!System.Text.RegularExpressions.Regex.IsMatch(id, @"\Aca-app-pub-[0-9]{16}/[0-9]{10}\z"))
                return field + " is not an AdMob ad unit ID.";
            if (!PrivacyPolicyUrl.StartsWith("https://"))
                return "set PrivacyPolicyUrl in MonetizationConfig.cs to the public https privacy policy page.";
            return null;
        }

        private static string Pick(string android, string ios, string testAndroid, string testIos)
        {
            bool iPhone = Application.platform == RuntimePlatform.IPhonePlayer;
#if RT_CLOSED_TEST
            return iPhone ? testIos : testAndroid;
#else
            string real = iPhone ? ios : android;
            if (Debug.isDebugBuild || IsTestFlight || string.IsNullOrEmpty(real)) return iPhone ? testIos : testAndroid;
            return real;
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern bool RT_IsTestFlight();
        private static bool IsTestFlight => RT_IsTestFlight();
#else
        private static bool IsTestFlight => false;
#endif
    }
}
