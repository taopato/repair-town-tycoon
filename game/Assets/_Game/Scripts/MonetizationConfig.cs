using UnityEngine;

namespace RepairTown
{
    // Store and ad identifiers. Fill the empty values in before the store release;
    // development builds always use Google's public test ad units.
    public static class MonetizationConfig
    {
        public const string AndroidRewardedId = "";
        public const string IosRewardedId = "";
        public const string PrivacyPolicyUrl = "https://control.builtwhys.space/repairtown/api/privacy";

        private const string TestAndroidRewarded = "ca-app-pub-3940256099942544/5224354917";
        private const string TestIosRewarded = "ca-app-pub-3940256099942544/1712485313";

        public static string RewardedUnitId { get { return Pick(AndroidRewardedId, IosRewardedId, TestAndroidRewarded, TestIosRewarded); } }

        // Null when the Android store bundle may be built.
        public static string StoreReleaseProblem()
        {
            if (string.IsNullOrEmpty(AndroidRewardedId))
                return "fill AndroidRewardedId in MonetizationConfig.cs with your AdMob rewarded ad unit ID.";
            if (AndroidRewardedId.Contains("3940256099942544"))
                return "MonetizationConfig still uses Google's test ad units.";
            if (!PrivacyPolicyUrl.StartsWith("https://"))
                return "set PrivacyPolicyUrl in MonetizationConfig.cs to the public https privacy policy page.";
            return null;
        }

        private static string Pick(string android, string ios, string testAndroid, string testIos)
        {
            bool iPhone = Application.platform == RuntimePlatform.IPhonePlayer;
            string real = iPhone ? ios : android;
            if (Debug.isDebugBuild || string.IsNullOrEmpty(real)) return iPhone ? testIos : testAndroid;
            return real;
        }
    }
}
