#if LEVELPLAY_INSTALLED
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Serialization;

[assembly: InternalsVisibleTo("Autech.LevelPlay.Editor")]

namespace Autech.LevelPlay
{
    /// <summary>
    /// Scene bootstrap component: configure everything in the Inspector, drop
    /// the prefab into the first scene, ads initialize on Start. Successor to
    /// VerifyAdmob with the same role and a near-identical field layout.
    /// </summary>
    public class VerifyLevelPlay : MonoBehaviour
    {
        [Header("Master Switch")]
        [Tooltip("OFF = ship ad-free: no SDK init, no consent dialog, no ATT prompt.")]
        [SerializeField] private bool adsEnabled = true;

        [Header("LevelPlay App Keys")]
        [SerializeField] private string androidAppKey = "";
        [SerializeField] private string iosAppKey = "";

        [Header("Ad Unit IDs - Android")]
        [SerializeField] private string androidBannerAdUnitId = "";
        [SerializeField] private string androidInterstitialAdUnitId = "";
        [SerializeField] private string androidRewardedAdUnitId = "";

        [Header("Ad Unit IDs - iOS")]
        [SerializeField] private string iosBannerAdUnitId = "";
        [SerializeField] private string iosInterstitialAdUnitId = "";
        [SerializeField] private string iosRewardedAdUnitId = "";

        [Header("Ad Display Settings")]
        [SerializeField] private BannerPosition bannerPosition = BannerPosition.Bottom;
        [SerializeField] private bool showBannerOnStart = true;
        [SerializeField] private bool useAdaptiveBanners = true;
        [SerializeField] private BannerSize preferredBannerSize = BannerSize.Adaptive;

        [Header("Remove Ads")]
        [SerializeField] private bool removeAds = false;

        [Header("Testing")]
        [Tooltip("Global ad test mode. Auto = test mode ON in Development builds and the Editor, OFF in production builds (iOS & Android). " +
                 "While active the integration test suite is enabled and the device's advertising ID is logged so you can register it as a " +
                 "LevelPlay test device — that's what makes your real in-game ad trigger points serve safe TEST ads.")]
        [SerializeField] private AdTestMode testMode = AdTestMode.AutoDetectDevelopmentBuild;
        [Tooltip("When test mode is active, auto-launch the test suite panel right after init. Leave OFF to keep the game's own ad flows " +
                 "testable; launch the suite on demand via LaunchTestSuite() or the 'Launch Test Suite' context menu.")]
        [SerializeField] private bool autoLaunchTestSuite = false;

        // The Inspector for this section is VerifyLevelPlayEditor: it shows the
        // local form's fields only while the form is on.
        [Header("Consent & Privacy")]
        [Tooltip("Show the consent form on first launch. Has no effect while Use Local Consent is off.")]
        [SerializeField] private bool showConsentDialog = true;
        [Tooltip("COPPA: flag all users as child-directed. Leave OFF for general-audience games. Applies with or without the consent form.")]
        [SerializeField] private bool tagForChildDirectedTreatment = false;

        [Tooltip("Collect consent with the package's own form. The app presents the iOS ATT prompt itself, right after it. " +
                 "The form is not a Google-certified CMP. Turn this off only if your own code collects consent.")]
        [SerializeField] private bool useLocalConsent = true;

        // Bootstraps saved before 2.0 chose between two consent paths, and the one
        // that was removed was on by default. This reads that old toggle so those
        // games move to the local form instead of silently asking for nothing. A
        // file too old to hold it loads it as on, for the same reason. The Inspector
        // turns it off for good the first time Use Local Consent is clicked.
        [FormerlySerializedAs("useInMobiConsent")]
        [HideInInspector]
        [SerializeField] private bool legacyConsentOn = true;

        [Tooltip("Present the iOS ATT prompt before init. Only matters while Use Local Consent is off: with the form on, " +
                 "the prompt is always presented.")]
        [SerializeField] private bool requestAttAuthorization = false;
        [Tooltip("How the two choices start on a FIRST ask. ON pre-ticks them, so the user opts out " +
                 "rather than in, which raises opt-in rates. Note that GDPR Recital 32 and the CJEU's Planet49 ruling " +
                 "say a pre-ticked box does not establish valid consent, so in the EEA/UK this weakens the consent " +
                 "this form collects. Re-opening the form always shows the user's real stored answer, never this default.")]
        [SerializeField] private bool defaultChoicesTicked = true;
        [Tooltip("Bump this whenever the privacy policy or the set of ad partners changes: " +
                 "answers given against an older version stop counting and the user is asked again.")]
        [SerializeField] private int consentPolicyVersion = 1;
        [Tooltip("ON = only ask where GDPR/UK GDPR applies, resolved from the user's IP on the " +
                 "first launch that needs an answer. Every failure path (timeout, no network, blocked endpoint) " +
                 "shows the form anyway, so a lookup problem can never silently skip somebody who should have " +
                 "been asked.")]
        [SerializeField] private bool onlyAskWhereGdprApplies = false;
        [Tooltip("Endpoint for that lookup. Must return a 'loc=XX' line. Cloudflare's trace endpoint is the " +
                 "default because it needs no account or API key. Point it at your own backend to avoid the " +
                 "third-party dependency, or clear it to fall back to the device region setting.")]
        [SerializeField] private string geoLookupUrl = "https://www.cloudflare.com/cdn-cgi/trace";
        [Tooltip("Seconds to wait for the geo lookup before giving up and showing the form anyway.")]
        [SerializeField] private int geoLookupTimeoutSeconds = 3;
        [Tooltip("The privacy policy the form links to.")]
        [SerializeField] private string privacyPolicyUrl = "https://autechsolutions.netlify.app/privacy-policy";

        // The Inspector hides both while the Meta adapter is not in the project.
        [Header("Meta Audience Network")]
        [Tooltip("Turn ON only if the game is played by both children and adults. Leave OFF for general-audience games.")]
        [SerializeField] private bool metaMixedAudience = false;
        [Tooltip("Send Meta its Limited Data Use flag for players who opt out through SetCcpaOptOut or decline the consent form. " +
                 "Meta checks the location itself and applies it only in the US states it covers, so other countries are not affected.")]
        [SerializeField] private bool metaLimitedDataUse = true;

        /// <summary>True once AdsManager finished initializing.</summary>
        public bool IsAdsManagerInitialized => AdsManager.Instance.IsInitialized;

        /// <summary>The consent flow this bootstrap runs, including one saved before 2.0.</summary>
        internal ConsentProvider SelectedConsentProvider
        {
            get
            {
                if (useLocalConsent || legacyConsentOn)
                {
                    return ConsentProvider.LocalForm;
                }

                return ConsentProvider.None;
            }
        }

        /// <summary>True when this bootstrap can put the consent form on screen.</summary>
        internal bool CanShowConsentForm
        {
            get
            {
                return adsEnabled && showConsentDialog && SelectedConsentProvider == ConsentProvider.LocalForm;
            }
        }

        /// <summary>True when this bootstrap raises the iOS ATT prompt. Mirrors AdsManager.InitializeAsync.</summary>
        internal bool RaisesAttPrompt
        {
            get
            {
                return adsEnabled && (requestAttAuthorization || SelectedConsentProvider == ConsentProvider.LocalForm);
            }
        }

        private void Start()
        {
            _ = InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            var manager = AdsManager.Instance;
            manager.ApplyConfiguration(BuildSettings());

            await manager.InitializeAsync();

            if (manager.IsInitialized && showBannerOnStart && !manager.RemoveAds)
            {
                manager.ShowBanner(true);
            }

            AdLog.Info("VerifyLevelPlay bootstrap complete.");
        }

        internal AdsManagerSettings BuildSettings()
        {
            ConsentProvider consentProvider = SelectedConsentProvider;

            return new AdsManagerSettings
            {
                AdsEnabled = adsEnabled,
                RemoveAds = removeAds,
                TestMode = testMode,
                AutoLaunchTestSuite = autoLaunchTestSuite,
                UseAdaptiveBanners = useAdaptiveBanners,
                PreferredBannerSize = preferredBannerSize,
                BannerPosition = bannerPosition,
                ShowConsentDialog = showConsentDialog,
                ConsentProvider = consentProvider,
                UseLocalConsent = consentProvider == ConsentProvider.LocalForm,
                DefaultChoicesTicked = defaultChoicesTicked,
                ConsentPolicyVersion = consentPolicyVersion,
                OnlyAskWhereGdprApplies = onlyAskWhereGdprApplies,
                GeoLookupUrl = geoLookupUrl,
                GeoLookupTimeoutSeconds = geoLookupTimeoutSeconds,
                RequestAttAuthorization = requestAttAuthorization,
                CcpaOptOut = false,
                TagForChildDirectedTreatment = tagForChildDirectedTreatment,
                MetaMixedAudience = metaMixedAudience,
                MetaLimitedDataUse = metaLimitedDataUse,
                PrivacyPolicyUrl = privacyPolicyUrl,
                AndroidAppKey = androidAppKey,
                IosAppKey = iosAppKey,
                AndroidBannerAdUnitId = androidBannerAdUnitId,
                AndroidInterstitialAdUnitId = androidInterstitialAdUnitId,
                AndroidRewardedAdUnitId = androidRewardedAdUnitId,
                IosBannerAdUnitId = iosBannerAdUnitId,
                IosInterstitialAdUnitId = iosInterstitialAdUnitId,
                IosRewardedAdUnitId = iosRewardedAdUnitId
            };
        }

        #region Public API (AdMob-package parity)

        public void SetRemoveAds(bool remove)
        {
            removeAds = remove;
            AdsManager.Instance.RemoveAds = remove;
        }

        public bool IsRemoveAdsEnabled() => AdsManager.Instance.RemoveAds;

        public void PurchaseRemoveAds() => SetRemoveAds(true);

        public void RestorePurchases() => AdsManager.Instance.ForceLoadFromStorage();

        public void ShowPrivacyOptionsForm() => AdsManager.Instance.ShowPrivacyOptionsForm();

        public bool ShouldShowPrivacyOptionsButton() => AdsManager.Instance.ShouldShowPrivacyOptionsButton();

        public bool CanUserRequestAds() => AdsManager.Instance.CanUserRequestAds();

        public bool IsAnyAdShowing() => AdsManager.Instance.IsShowingAd;

        public bool IsBannerVisible() => AdsManager.Instance.IsBannerVisible();

        public bool IsInterstitialReady() => AdsManager.Instance.IsInterstitialReady();

        public bool IsRewardedReady() => AdsManager.Instance.IsRewardedReady();

        #endregion

        #region Context Menu (editor testing)

        [ContextMenu("Show Interstitial")]
        public void TestShowInterstitial() => AdsManager.Instance.ShowInterstitial();

        [ContextMenu("Show Rewarded")]
        public void TestShowRewarded() => AdsManager.Instance.ShowRewarded();

        [ContextMenu("Toggle Banner")]
        public void TestToggleBanner() => AdsManager.Instance.ShowBanner(!AdsManager.Instance.IsBannerVisible());

        [ContextMenu("Toggle Remove Ads")]
        public void TestToggleRemoveAds() => SetRemoveAds(!AdsManager.Instance.RemoveAds);

        [ContextMenu("Show Privacy Options")]
        public void TestShowPrivacyOptions() => ShowPrivacyOptionsForm();

        [ContextMenu("Launch Test Suite")]
        public void TestLaunchTestSuite() => AdsManager.Instance.LaunchTestSuite();

        [ContextMenu("Reset Stored Consent (Testing)")]
        public void TestResetConsent() => AdsManager.Instance.ResetConsentForTesting();

        [ContextMenu("Log Debug Status")]
        public void TestLogDebugStatus() => AdsManager.Instance.LogDebugStatus();

        #endregion
    }
}
#endif // LEVELPLAY_INSTALLED
