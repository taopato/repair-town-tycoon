using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if RT_ADMOB
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
#endif
#if RT_ATT && UNITY_IOS && !UNITY_EDITOR
using Unity.Advertisement.IosSupport;
#endif

namespace RepairTown
{
    // Rewarded and interstitial ads. AdMob with the Google consent form when the package is installed (RT_ADMOB);
    // otherwise a simulated backend in the editor, development and desktop builds, and no ads in release phone builds.
    public sealed class AdService : MonoBehaviour
    {
        public static AdService Instance { get; private set; }
        public float LastRewardedAt { get; private set; } = -9999f;
        public float LastInterstitialAt { get; private set; } = -9999f;

        private readonly Queue<Action> mainThread = new Queue<Action>();
        private bool simulated;
        private bool instant;
        private bool showing;

        public static bool RewardedReady { get { return Instance != null && !Instance.showing && Instance.HasRewarded(); } }
        public static bool PrivacyOptionsRequired { get { return Instance != null && Instance.NeedsPrivacyOptions(); } }

        // instantForTests: simulated ads that pay out in the same frame.
        public static AdService Create(bool instantForTests)
        {
            if (Instance != null) return Instance;
            GameObject host = new GameObject("Ad service");
            DontDestroyOnLoad(host);
            Instance = host.AddComponent<AdService>();
            Instance.instant = instantForTests;
#if RT_ADMOB
            // AdMob runs on phones and in the editor only; desktop test players use the simulation.
            Instance.simulated = instantForTests || !(Application.isMobilePlatform || Application.isEditor);
#else
            Instance.simulated = instantForTests || Application.isEditor || Debug.isDebugBuild || !Application.isMobilePlatform;
#endif
            if (Instance.simulated) return Instance;
            Instance.StartCoroutine(Instance.AskTrackingThenStart());
            return Instance;
        }

        // On iPhone, Apple's tracking question (RT_ATT) comes before the consent form and the first ad request.
        private IEnumerator AskTrackingThenStart()
        {
#if RT_ATT && UNITY_IOS && !UNITY_EDITOR
            if (ATTrackingStatusBinding.GetAuthorizationTrackingStatus() == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED)
            {
                // iOS shows the question only while the app is active in the foreground.
                while (!Application.isFocused) yield return null;
                yield return new WaitForSecondsRealtime(1f);
                ATTrackingStatusBinding.RequestAuthorizationTracking();
                float giveUp = Time.realtimeSinceStartup + 60f;
                while (ATTrackingStatusBinding.GetAuthorizationTrackingStatus() == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED && Time.realtimeSinceStartup < giveUp)
                    yield return null;
                Debug.Log("[Ads] Takip izni: " + ATTrackingStatusBinding.GetAuthorizationTrackingStatus());
            }
#endif
            try { StartAds(); }
            catch (Exception error) { Debug.LogWarning("[Ads] Start failed: " + error.Message); }
            yield break;
        }

        public static void ShowRewarded(Action<bool> done)
        {
            if (!RewardedReady) { done(false); return; }
            Instance.LastRewardedAt = Time.realtimeSinceStartup;
            Instance.showing = true;
            Action<bool> finish = ok => { Instance.showing = false; done(ok); };
            if (Instance.simulated) { Instance.Simulate(finish); return; }
            Instance.ShowRewardedAd(finish);
        }

        public static bool TryShowInterstitial()
        {
            if (Instance == null || Instance.showing || Instance.simulated) return false;
            if (!Instance.ShowInterstitialAd()) return false;
            Instance.LastInterstitialAt = Time.realtimeSinceStartup;
            return true;
        }

        public static void ShowPrivacyOptions(Action done)
        {
            if (Instance == null || !Instance.NeedsPrivacyOptions()) { done(); return; }
            Instance.OpenPrivacyOptions(done);
        }

        private void Post(Action action)
        {
            lock (mainThread) mainThread.Enqueue(action);
        }

        private void Update()
        {
            while (true)
            {
                Action next;
                lock (mainThread)
                {
                    if (mainThread.Count == 0) break;
                    next = mainThread.Dequeue();
                }
                next();
            }
            KeepAdsLoaded();
        }

        private void Simulate(Action<bool> finish)
        {
            Debug.Log("[Ads] Simulated rewarded ad");
            if (instant) finish(true);
            else StartCoroutine(SimulatedWait(finish));
        }

        private static IEnumerator SimulatedWait(Action<bool> finish)
        {
            yield return new WaitForSecondsRealtime(0.8f);
            finish(true);
        }

#if RT_ADMOB
        private RewardedAd rewarded;
        private InterstitialAd interstitial;
        private bool sdkStarted;
        private bool loadingRewarded;
        private bool loadingInterstitial;
        private float retryRewardedAt;
        private float retryInterstitialAt;

        private bool HasRewarded() { return simulated || (rewarded != null && rewarded.CanShowAd()); }

        private bool NeedsPrivacyOptions()
        {
            return !simulated && ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
        }

        private void StartAds()
        {
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            // Consent first (EEA/UK and US states); ads start once the form says ads may be requested.
            ConsentInformation.Update(new ConsentRequestParameters(), updateError => Post(() =>
            {
                if (updateError != null) Debug.LogWarning("[Ads] Consent update failed: " + updateError.Message);
                ConsentForm.LoadAndShowConsentFormIfRequired(formError => Post(() =>
                {
                    if (formError != null) Debug.LogWarning("[Ads] Consent form failed: " + formError.Message);
                    StartSdkIfAllowed();
                }));
            }));
            StartSdkIfAllowed();
        }

        private void StartSdkIfAllowed()
        {
            if (sdkStarted || !ConsentInformation.CanRequestAds()) return;
            sdkStarted = true;
            MobileAds.SetiOSAppPauseOnBackground(true);
            MobileAds.SetRequestConfiguration(new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.PG });
            MobileAds.Initialize(status => Post(() => { retryRewardedAt = 0f; retryInterstitialAt = 0f; }));
        }

        private void KeepAdsLoaded()
        {
            if (!sdkStarted || showing) return;
            if (rewarded == null && !loadingRewarded && Time.realtimeSinceStartup >= retryRewardedAt) LoadRewarded();
            if (interstitial == null && !loadingInterstitial && Time.realtimeSinceStartup >= retryInterstitialAt) LoadInterstitial();
        }

        private void LoadRewarded()
        {
            loadingRewarded = true;
            RewardedAd.Load(MonetizationConfig.RewardedUnitId, new AdRequest(), (ad, error) => Post(() =>
            {
                loadingRewarded = false;
                if (error != null || ad == null) { retryRewardedAt = Time.realtimeSinceStartup + 30f; return; }
                rewarded = ad;
            }));
        }

        private void LoadInterstitial()
        {
            loadingInterstitial = true;
            InterstitialAd.Load(MonetizationConfig.InterstitialUnitId, new AdRequest(), (ad, error) => Post(() =>
            {
                loadingInterstitial = false;
                if (error != null || ad == null) { retryInterstitialAt = Time.realtimeSinceStartup + 60f; return; }
                interstitial = ad;
            }));
        }

        private void ShowRewardedAd(Action<bool> finish)
        {
            RewardedAd ad = rewarded;
            rewarded = null;
            bool finished = false;
            Action<bool> once = ok => { if (finished) return; finished = true; finish(ok); };
            ad.OnAdFullScreenContentClosed += () => Post(() => { ad.Destroy(); StartCoroutine(FinishAfterClose(once)); });
            ad.OnAdFullScreenContentFailed += error => Post(() => { ad.Destroy(); once(false); });
            // The reward is paid as soon as AdMob reports it; closing without it pays nothing.
            ad.Show(reward => Post(() => once(true)));
        }

        // The reward callback can arrive just after the close event; give it a moment before reporting no reward.
        private static IEnumerator FinishAfterClose(Action<bool> once)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            once(false);
        }

        private bool ShowInterstitialAd()
        {
            if (interstitial == null || !interstitial.CanShowAd()) return false;
            InterstitialAd ad = interstitial;
            interstitial = null;
            showing = true;
            ad.OnAdFullScreenContentClosed += () => Post(() => { showing = false; ad.Destroy(); });
            ad.OnAdFullScreenContentFailed += error => Post(() => { showing = false; ad.Destroy(); });
            ad.Show();
            return true;
        }

        private void OpenPrivacyOptions(Action done)
        {
            ConsentForm.ShowPrivacyOptionsForm(error => Post(() =>
            {
                if (error != null) Debug.LogWarning("[Ads] Privacy options failed: " + error.Message);
                done();
            }));
        }
#else
        private bool HasRewarded() { return simulated; }
        private bool NeedsPrivacyOptions() { return false; }
        private void StartAds() { }
        private void KeepAdsLoaded() { }
        private void ShowRewardedAd(Action<bool> finish) { finish(false); }
        private bool ShowInterstitialAd() { return false; }
        private void OpenPrivacyOptions(Action done) { done(); }
#endif
    }
}
