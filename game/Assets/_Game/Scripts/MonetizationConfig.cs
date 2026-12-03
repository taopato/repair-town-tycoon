using UnityEngine;

namespace RepairTown
{
    // Store and ad identifiers. Fill the empty values in before the store release;
    // development builds always use Google's public test ad units.
    public static class MonetizationConfig
    {
        public const string AndroidRewardedId = "";
        public const string AndroidInterstitialId = "";
        public const string IosRewardedId = "";
        public const string IosInterstitialId = "";
        public const string PrivacyPolicyUrl = "https://control.builtwhys.space/repairtown/api/privacy";

        private const string TestAndroidRewarded = "ca-app-pub-3940256099942544/5224354917";
        private const string TestAndroidInterstitial = "ca-app-pub-3940256099942544/1033173712";
        private const string TestIosRewarded = "ca-app-pub-3940256099942544/1712485313";
        private const string TestIosInterstitial = "ca-app-pub-3940256099942544/4411468910";

        public static string RewardedUnitId { get { return Pick(AndroidRewardedId, IosRewardedId, TestAndroidRewarded, TestIosRewarded); } }
        public static string InterstitialUnitId { get { return Pick(AndroidInterstitialId, IosInterstitialId, TestAndroidInterstitial, TestIosInterstitial); } }

        // Null when the Android store bundle may be built.
        public static string StoreReleaseProblem()
        {
            if (string.IsNullOrEmpty(AndroidRewardedId) || string.IsNullOrEmpty(AndroidInterstitialId))
                return "fill AndroidRewardedId and AndroidInterstitialId in MonetizationConfig.cs with your AdMob ad unit IDs.";
            if (AndroidRewardedId.Contains("3940256099942544") || AndroidInterstitialId.Contains("3940256099942544"))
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
