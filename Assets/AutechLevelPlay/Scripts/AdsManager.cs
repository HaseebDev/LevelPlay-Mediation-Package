#if LEVELPLAY_INSTALLED
using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Services.LevelPlay;
using LevelPlaySdk = Unity.Services.LevelPlay.LevelPlay;

namespace Autech.LevelPlay
{
    /// <summary>
    /// Settings snapshot applied via <see cref="AdsManager.ApplyConfiguration"/>.
    /// Mirrors the Autech AdMob package pattern (AdsManagerSettings struct).
    /// </summary>
    public struct AdsManagerSettings
    {
        public bool AdsEnabled;
        public bool RemoveAds;
        public AdTestMode TestMode;
        public bool AutoLaunchTestSuite;
        public bool UseAdaptiveBanners;
        public BannerSize PreferredBannerSize;
        public BannerPosition BannerPosition;
        public bool ShowConsentDialog;

        /// <summary>
        /// True selects the local consent form, whatever <see cref="ConsentProvider"/>
        /// says. False leaves the choice to that field.
        /// </summary>
        public bool UseLocalConsent;

        /// <summary>
        /// Which consent flow runs on init. The default is the local form;
        /// <see cref="Autech.LevelPlay.ConsentProvider.None"/> runs no consent flow.
        /// </summary>
        public ConsentProvider ConsentProvider;

        public bool DefaultChoicesTicked;
        public int ConsentPolicyVersion;
        public bool OnlyAskWhereGdprApplies;
        public string GeoLookupUrl;
        public int GeoLookupTimeoutSeconds;
        public bool RequestAttAuthorization;
        public bool CcpaOptOut;
        public bool TagForChildDirectedTreatment;

        /// <summary>Meta only: the game is played by both children and adults.</summary>
        public bool MetaMixedAudience;

        /// <summary>
        /// Meta only: send Limited Data Use for players who opted out or declined.
        /// The bootstrap turns this on; settings built in code must set it.
        /// </summary>
        public bool MetaLimitedDataUse;

        public string PrivacyPolicyUrl;
        public string AndroidAppKey;
        public string IosAppKey;
        public string AndroidBannerAdUnitId;
        public string AndroidInterstitialAdUnitId;
        public string AndroidRewardedAdUnitId;
        public string IosBannerAdUnitId;
        public string IosInterstitialAdUnitId;
        public string IosRewardedAdUnitId;
    }

    /// <summary>
    /// Central LevelPlay (Unity Ads) ads orchestrator. Drop-in successor to
    /// Autech.Admob.AdsManager: same singleton access, same Show*/Is*Ready
    /// call shapes, same RemoveAds events and persistence.
    /// Initialization order (compliance-critical): consent flags → iOS ATT
    /// prompt → LevelPlay.Init → ad loading.
    /// </summary>
    public class AdsManager : MonoBehaviour
    {
        private static AdsManager instance;
        private static readonly object instanceLock = new object();

        /// <summary>Singleton instance; auto-creates a persistent GameObject when missing.</summary>
        public static AdsManager Instance
        {
            get
            {
                if (instance != null) return instance;

                lock (instanceLock)
                {
                    if (instance == null)
                    {
                        var existing = FindAnyObjectByType<AdsManager>();
                        if (existing != null)
                        {
                            instance = existing;
                        }
                        else
                        {
                            var go = new GameObject("AdsManager (Autech.LevelPlay)");
                            instance = go.AddComponent<AdsManager>();
                        }
                    }
                }

                return instance;
            }
        }

        /// <summary>Fired when the RemoveAds state changes; bool = new state.</summary>
        public static Action<bool> OnRemoveAdsChanged;

        /// <summary>Fired when the RemoveAds state finishes loading from storage.</summary>
        public static Action<bool> OnRemoveAdsLoadedFromStorage;

        private readonly AdConfiguration config = new AdConfiguration();
        private AdPersistenceManager persistenceManager;
        private LocalConsentManager localConsentManager;
        private MediationConsentManager mediationConsentManager;

        private BannerAdController bannerController;
        private InterstitialAdController interstitialController;
        private RewardedAdController rewardedController;

        private bool isInitialized;
        private bool isInitializing;
        private bool isShowingAd;

        public bool IsInitialized => isInitialized;
        public bool IsShowingAd => isShowingAd;

        /// <summary>True when ads run in test mode for this build (Development build / Editor under Auto, or forced On).</summary>
        public bool IsTestMode => config.IsTestModeActive;

        /// <summary>Local consent component; only drives the flow while the local form is the consent provider.</summary>
        public LocalConsentManager LocalConsent => localConsentManager;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);

            persistenceManager = new AdPersistenceManager();
            persistenceManager.OnRemoveAdsLoadedFromStorage += loaded =>
            {
                config.RemoveAds = loaded;
                OnRemoveAdsLoadedFromStorage?.Invoke(loaded);
            };

            localConsentManager = new LocalConsentManager(config);
            mediationConsentManager = new MediationConsentManager(config, localConsentManager);

            // Changing the choice in the local form re-pushes the flags to the networks.
            localConsentManager.OnConsentChanged += _ => mediationConsentManager.Apply();
        }

        #region Initialization

        /// <summary>
        /// Apply settings; call before <see cref="InitializeAsync"/>. Once
        /// initialization has started, <see cref="AdsManagerSettings.RemoveAds"/> is
        /// ignored and the live value stays; change it through <see cref="RemoveAds"/>.
        /// </summary>
        public void ApplyConfiguration(AdsManagerSettings settings)
        {
            // This manager outlives scene loads but the bootstrap does not, so a
            // reloaded scene applies its Inspector settings here again. The stored
            // purchase is only read during the first start, so taking the Inspector
            // value now would show ads to a Remove Ads owner until the next launch.
            bool hasStarted = isInitialized || isInitializing;
            if (!hasStarted)
            {
                config.RemoveAds = settings.RemoveAds;
            }

            config.AdsEnabled = settings.AdsEnabled;
            config.TestMode = settings.TestMode;
            config.AutoLaunchTestSuite = settings.AutoLaunchTestSuite;
            config.UseAdaptiveBanners = settings.UseAdaptiveBanners;
            config.PreferredBannerSize = settings.PreferredBannerSize;
            config.BannerPosition = settings.BannerPosition;
            config.ShowConsentDialog = settings.ShowConsentDialog;
            config.ConsentProvider = ResolveConsentProvider(settings);
            config.OnlyAskWhereGdprApplies = settings.OnlyAskWhereGdprApplies;
            config.GeoLookupUrl = settings.GeoLookupUrl;
            if (settings.GeoLookupTimeoutSeconds > 0)
            {
                config.GeoLookupTimeoutSeconds = settings.GeoLookupTimeoutSeconds;
            }
            config.DefaultChoicesTicked = settings.DefaultChoicesTicked;
            if (settings.ConsentPolicyVersion > 0)
            {
                config.ConsentPolicyVersion = settings.ConsentPolicyVersion;
            }
            config.RequestAttAuthorization = settings.RequestAttAuthorization;

            // The player's own opt-out outlives the launch it was made in.
            config.CcpaOptOut = settings.CcpaOptOut || CcpaOptOutStore.IsOptedOut;
            config.TagForChildDirectedTreatment = settings.TagForChildDirectedTreatment;
            config.MetaMixedAudience = settings.MetaMixedAudience;
            config.MetaLimitedDataUse = settings.MetaLimitedDataUse;

            if (!string.IsNullOrEmpty(settings.PrivacyPolicyUrl))
            {
                config.PrivacyPolicyUrl = settings.PrivacyPolicyUrl;
            }

            config.AndroidAppKey = settings.AndroidAppKey;
            config.IosAppKey = settings.IosAppKey;
            config.AndroidBannerAdUnitId = settings.AndroidBannerAdUnitId;
            config.AndroidInterstitialAdUnitId = settings.AndroidInterstitialAdUnitId;
            config.AndroidRewardedAdUnitId = settings.AndroidRewardedAdUnitId;
            config.IosBannerAdUnitId = settings.IosBannerAdUnitId;
            config.IosInterstitialAdUnitId = settings.IosInterstitialAdUnitId;
            config.IosRewardedAdUnitId = settings.IosRewardedAdUnitId;
        }

        /// <summary>
        /// The consent provider a settings snapshot selects. UseLocalConsent wins;
        /// a snapshot that sets neither field gets the local form.
        /// </summary>
        internal static ConsentProvider ResolveConsentProvider(AdsManagerSettings settings)
        {
            if (settings.UseLocalConsent)
            {
                return ConsentProvider.LocalForm;
            }

            return settings.ConsentProvider;
        }

        /// <summary>
        /// Full startup flow: stored RemoveAds → consent dialog + privacy flags →
        /// iOS ATT prompt → LevelPlay init → ad unit loading → optional test suite.
        /// Safe to await from a fire-and-forget context.
        /// </summary>
        public async Task InitializeAsync()
        {
            if (isInitialized || isInitializing)
            {
                AdLog.Info("InitializeAsync skipped (already initialized/initializing).");
                return;
            }

            isInitializing = true;

            try
            {
                if (!config.AdsEnabled)
                {
                    AdLog.Info("Ads disabled by configuration — skipping consent, ATT, and SDK init.");
                    return;
                }

#if UNITY_IOS && !UNITY_EDITOR
                // The old AdMob/UMP build crashed at launch on Apple silicon
                // Macs; LevelPlay is likewise unsupported there. An iOS build
                // running as an "iPad app on Mac" always runs ad-free.
                if (UnityEngine.iOS.Device.iosAppOnMac)
                {
                    AdLog.Info("iOS app running on Mac — ads disabled (LevelPlay supports iOS/Android only).");
                    return;
                }
#endif

                if (persistenceManager.HasRemoveAdsDataInStorage())
                {
                    config.RemoveAds = persistenceManager.LoadRemoveAdsStatus();
                }

                // 1. Consent BEFORE init: LevelPlay wants CCPA/COPPA flags pre-init,
                //    and GDPR consent must exist before any personalized request.
                AdLog.Info($"Consent path: {DescribeConsentProvider(config.ConsentProvider)}.");

                if (config.UseLocalConsent)
                {
                    // The adapters read IABTCF_* straight out of native storage. A TC
                    // string left behind by an earlier build's consent platform would
                    // keep saying "consented" and could override a user who declines in
                    // the local form, silently. Without a form or an answer there is
                    // nothing to override, so the values stay.
                    if (config.ShowConsentDialog || localConsentManager.HasStoredConsent)
                    {
                        StaleTcfStorage.Clear();
                    }

                    await localConsentManager.InitializeConsentAsync();
                }
                else
                {
                    // No provider: leave native storage alone. An app that runs its
                    // own CMP keeps the IABTCF_* values it wrote, and the adapters
                    // read them directly.
                    AdLog.Warn("No consent provider selected: no consent form is shown and this package " +
                               "passes no GDPR decision to the ad networks.");
                }

                // Applies the CCPA/COPPA and Meta flags and, on the local path, hands
                // the GDPR decision to LevelPlay. Not every adapter uses it, see
                // ConsentSegment.
                mediationConsentManager.Apply();

                // 2. ATT BEFORE init: Unity requires the ATT prompt before
                //    initializing any SDK that may access the IDFA, and step 3 below
                //    reads the resolved status, so this must not be skipped.
                //
                //    The local form always raises the prompt: without it the status
                //    stays NotDetermined and the IDFA is all-zeros for the life of the
                //    app. With no consent provider only requestAttAuthorization does.
                bool raisesAttPrompt = config.RequestAttAuthorization || config.UseLocalConsent;

                AdLog.Info($"ATT plan: raisesPrompt={raisesAttPrompt} " +
                           $"(requestAtt={config.RequestAttAuthorization} consentProvider={config.ConsentProvider}).");

                if (raisesAttPrompt)
                {
                    await AttManager.RequestAuthorizationAsync();
                }
                else
                {
                    AdLog.Info("No ATT trigger configured, skipping the prompt entirely.");
                }

                AdLog.Info($"ATT settled at {AttManager.Status} before init.");

                // 3. Meta Audience Network requires its advertiser-tracking flag
                //    BEFORE LevelPlay init, and no adapter derives it from the ATT
                //    status for you. Safe no-op when Meta is not in the build.
                MetaAudienceNetwork.ApplyAdvertiserTracking(AttManager.IsAuthorized);

                if (!config.HasAppKey)
                {
                    AdLog.Error("No LevelPlay app key configured for this platform — init aborted.");
                    return;
                }

                // 4. Test mode (auto-on in Development builds) must be flagged
                //    before Init: this enables the integration test suite. Test
                //    ads at your real trigger points additionally require this
                //    device to be registered as a test device — the advertising
                //    ID for that is logged below after a successful init.
                if (config.IsTestModeActive)
                {
                    LevelPlaySdk.SetMetaData("is_test_suite", "enable");
                    LogTestModeBanner();
                }

                // 5. Initialize the SDK and await the result event.
                var initCompletion = new TaskCompletionSource<bool>();

                Action<LevelPlayConfiguration> onSuccess = null;
                Action<LevelPlayInitError> onFailure = null;

                onSuccess = configuration =>
                {
                    LevelPlaySdk.OnInitSuccess -= onSuccess;
                    LevelPlaySdk.OnInitFailed -= onFailure;
                    initCompletion.TrySetResult(true);
                };
                onFailure = error =>
                {
                    LevelPlaySdk.OnInitSuccess -= onSuccess;
                    LevelPlaySdk.OnInitFailed -= onFailure;
                    AdLog.Error($"LevelPlay init failed: {error}");
                    initCompletion.TrySetResult(false);
                };

                LevelPlaySdk.OnInitSuccess += onSuccess;
                LevelPlaySdk.OnInitFailed += onFailure;
                LevelPlaySdk.Init(config.AppKey);

                var initOk = await initCompletion.Task;
                if (!initOk) return;

                // 5. Ad objects may only be created after successful init.
                CreateControllersAndLoad();

                isInitialized = true;
                AdLog.Info("Initialized.");

                if (config.IsTestModeActive)
                {
                    LogTestDeviceAdvertisingId();

                    if (config.AutoLaunchTestSuite)
                    {
                        LaunchTestSuite();
                    }
                    else
                    {
                        AdLog.Info("Test mode ACTIVE — integration test suite is enabled but not auto-launched. " +
                                  "Call AdsManager.Instance.LaunchTestSuite() (or the VerifyLevelPlay 'Launch Test Suite' context menu) to open it.");
                    }
                }
            }
            finally
            {
                isInitializing = false;
            }
        }

        private void CreateControllersAndLoad()
        {
            if (!string.IsNullOrEmpty(config.RewardedAdUnitId))
            {
                rewardedController = new RewardedAdController(config.RewardedAdUnitId);
                rewardedController.LoadAd();
            }

            if (!string.IsNullOrEmpty(config.InterstitialAdUnitId))
            {
                interstitialController = new InterstitialAdController(config.InterstitialAdUnitId);
                interstitialController.LoadAd();
            }

            if (!string.IsNullOrEmpty(config.BannerAdUnitId))
            {
                bannerController = new BannerAdController(config);
                bannerController.LoadBanner();
            }
        }

        #endregion

        #region Banner Ads

        public void LoadBanner()
        {
            bannerController?.LoadBanner();
        }

        public void ShowBanner(bool show)
        {
            if (show && config.RemoveAds)
            {
                AdLog.Info("Banner suppressed (RemoveAds active).");
                return;
            }

            bannerController?.ShowBanner(show);
        }

        /// <summary>Alias kept for AdMob-package parity (used by init wrappers).</summary>
        public void SetInitialBannerVisibility(bool show) => ShowBanner(show);

        public void SetBannerPosition(BannerPosition position)
        {
            bannerController?.SetBannerPosition(position);
        }

        public bool IsBannerLoaded() => bannerController?.IsBannerLoaded ?? false;

        public bool IsBannerVisible() => bannerController?.IsBannerVisible ?? false;

        public Vector2 GetBannerSize() => bannerController?.GetBannerSize() ?? Vector2.zero;

        #endregion

        #region Interstitial Ads

        public void ShowInterstitial(Action onSuccess, Action onFailure)
        {
            if (config.RemoveAds)
            {
                AdLog.Info("Interstitial suppressed (RemoveAds active).");
                onSuccess?.Invoke();
                return;
            }

            if (interstitialController == null || !TrySetAdShowing())
            {
                onFailure?.Invoke();
                return;
            }

            interstitialController.Show(
                onSuccess: () => { ClearAdShowing(); onSuccess?.Invoke(); },
                onFailure: () => { ClearAdShowing(); onFailure?.Invoke(); });
        }

        public void ShowInterstitial(Action onSuccess) => ShowInterstitial(onSuccess, null);

        public void ShowInterstitial() => ShowInterstitial(null, null);

        public bool IsInterstitialReady() => interstitialController?.IsReady ?? false;

        #endregion

        #region Rewarded Ads

        /// <summary>
        /// Show a rewarded ad. onRewarded fires when the user earns the reward
        /// (LevelPlay may deliver it after close), onSuccess when the ad closes,
        /// onFailure when unavailable or display fails. A reward that arrives
        /// late still goes to the onRewarded of the show it was earned in, even
        /// if a later show has started. Rewarded ads are user-initiated and
        /// therefore NOT gated by RemoveAds.
        /// </summary>
        public void ShowRewarded(Action<LevelPlayReward> onRewarded, Action onSuccess, Action onFailure)
        {
            if (rewardedController == null || !TrySetAdShowing())
            {
                onFailure?.Invoke();
                return;
            }

            rewardedController.Show(
                onRewarded: onRewarded,
                onSuccess: () => { ClearAdShowing(); onSuccess?.Invoke(); },
                onFailure: () => { ClearAdShowing(); onFailure?.Invoke(); });
        }

        public void ShowRewarded(Action onSuccess, Action onFailure) => ShowRewarded(null, onSuccess, onFailure);

        public void ShowRewarded(Action onSuccess) => ShowRewarded(null, onSuccess, null);

        public void ShowRewarded() => ShowRewarded(null, null, null);

        public bool IsRewardedReady() => rewardedController?.IsReady ?? false;

        #endregion

        #region Remove Ads

        /// <summary>RemoveAds state; setting persists and fires <see cref="OnRemoveAdsChanged"/>.</summary>
        public bool RemoveAds
        {
            get => config.RemoveAds;
            set
            {
                if (config.RemoveAds == value) return;

                config.RemoveAds = value;
                try
                {
                    persistenceManager.SaveRemoveAdsStatus(value);
                }
                catch (Exception e)
                {
                    AdLog.Error($"Failed to persist RemoveAds: {e.Message}");
                }

                if (value)
                {
                    ShowBanner(false);
                }

                OnRemoveAdsChanged?.Invoke(value);
            }
        }

        public void ForceLoadFromStorage()
        {
            config.RemoveAds = persistenceManager.LoadRemoveAdsStatus();
        }

        public void ForceSaveToStorage()
        {
            persistenceManager.SaveRemoveAdsStatus(config.RemoveAds);
        }

        public void ClearRemoveAdsData()
        {
            persistenceManager.ClearRemoveAdsData();
            config.RemoveAds = false;
        }

        public bool HasRemoveAdsDataInStorage() => persistenceManager.HasRemoveAdsDataInStorage();

        #endregion

        #region Consent

        /// <summary>Re-open the consent dialog so the user can change their choice. No-op while ads are disabled.</summary>
        public void ShowPrivacyOptionsForm()
        {
            if (!config.AdsEnabled)
            {
                return;
            }

            if (config.UseLocalConsent)
            {
                localConsentManager.ShowPrivacyOptionsForm();
                return;
            }

            AdLog.Info("No consent provider selected, so there is no privacy options form to show.");
        }

        /// <summary>
        /// False while ads are disabled or no consent provider is selected: there
        /// is no consent to manage, so settings hide the button.
        /// </summary>
        public bool ShouldShowPrivacyOptionsButton()
        {
            if (!config.AdsEnabled)
            {
                return false;
            }

            if (config.UseLocalConsent)
            {
                return localConsentManager.ShouldShowPrivacyOptionsButton();
            }

            return false;
        }

        /// <summary>Consent gates personalization, not serving, so with no provider ads can always be requested.</summary>
        public bool CanUserRequestAds()
        {
            if (config.UseLocalConsent)
            {
                return localConsentManager.CanUserRequestAds();
            }

            return true;
        }

        /// <summary>"Personalized" | "NonPersonalized" | "Unknown". Always "Unknown" with no consent provider.</summary>
        public string GetConsentType()
        {
            if (config.UseLocalConsent)
            {
                return localConsentManager.GetConsentType();
            }

            return "Unknown";
        }

        /// <summary>The consent provider as the init log and the debug snapshot name it.</summary>
        private static string DescribeConsentProvider(ConsentProvider provider)
        {
            if (provider == ConsentProvider.LocalForm)
            {
                return "local form";
            }

            return "none (no consent provider selected)";
        }

        /// <summary>TESTING ONLY: clear the stored answer so the form shows again next launch.</summary>
        public void ResetConsentForTesting()
        {
            localConsentManager.ResetConsentForTesting();
        }

        /// <summary>The player's US opt-out, for showing the settings toggle in its current state.</summary>
        public bool IsCcpaOptedOut => config.CcpaOptOut;

        /// <summary>
        /// CCPA/US-state "do not sell or share" opt-out toggle. The choice is saved
        /// and applied on every later launch. With the Meta adapter in the build it
        /// also turns on Meta's Limited Data Use.
        /// </summary>
        public void SetCcpaOptOut(bool optedOut)
        {
            config.CcpaOptOut = optedOut;
            CcpaOptOutStore.Save(optedOut);
            LevelPlayPrivacySettings.SetCCPA(optedOut);
            mediationConsentManager.ApplyMetaLimitedDataUse();
        }

        /// <summary>
        /// One-shot snapshot of every privacy/consent/ATT value currently in effect —
        /// for the demo debug panel, so you can verify on device that consent and ATT
        /// were actually collected. The advertising ID is fetched separately via
        /// <see cref="RequestAdvertisingId"/> (it's async).
        /// </summary>
        public string GetPrivacyDebugSnapshot()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("===== PRIVACY / CONSENT SNAPSHOT =====");
            sb.AppendLine($"Ads enabled: {config.AdsEnabled} | RemoveAds: {config.RemoveAds} | Test mode: {config.IsTestModeActive}");
            string attTrigger = "none";
            if (config.UseLocalConsent || config.RequestAttAuthorization)
            {
                attTrigger = "app AttManager";
            }
            sb.AppendLine($"ATT trigger: {attTrigger}");
            sb.AppendLine($"ATT status: {AttManager.Status} (authorized={AttManager.IsAuthorized})");
            sb.AppendLine($"CCPA opt-out: {config.CcpaOptOut} | COPPA: {config.TagForChildDirectedTreatment}");
            sb.AppendLine($"Consent source: {DescribeConsentProvider(config.ConsentProvider)}");
            if (config.UseLocalConsent)
            {
                sb.Append(localConsentManager.GetConsentDebugSnapshot());
            }
            sb.AppendLine($"Can request ads: {CanUserRequestAds()} | Privacy options available: {ShouldShowPrivacyOptionsButton()}");
            sb.Append("=====================================");
            return sb.ToString();
        }

        /// <summary>
        /// Async-fetch the device advertising ID (IDFA on iOS / GAID on Android) and
        /// deliver it to <paramref name="onResult"/>. For the debug panel. On iOS the
        /// IDFA is all-zeros until ATT is authorized.
        /// </summary>
        public void RequestAdvertisingId(Action<string> onResult)
        {
            try
            {
                bool requested = Application.RequestAdvertisingIdentifierAsync(
                    (string id, bool trackingEnabled, string error) =>
                    {
                        if (!string.IsNullOrEmpty(id))
                            onResult?.Invoke($"{id} (tracking enabled: {trackingEnabled})");
                        else
                            onResult?.Invoke($"unavailable ({error})");
                    });
                if (!requested)
                    onResult?.Invoke("not supported on this platform / Editor");
            }
            catch (Exception e)
            {
                onResult?.Invoke($"error: {e.Message}");
            }
        }

        #endregion

        #region Test Mode

        /// <summary>
        /// Launch the LevelPlay integration test suite (the in-app panel that
        /// verifies each network and loads/shows test ads on demand). No-op when
        /// test mode is OFF — the required <c>is_test_suite</c> metadata is only
        /// set before init while test mode is active.
        /// </summary>
        public void LaunchTestSuite()
        {
            if (!config.IsTestModeActive)
            {
                AdLog.Warn("LaunchTestSuite ignored — test mode is OFF. " +
                                 "Set TestMode to AlwaysOn (or make a Development Build) so the test-suite metadata is enabled before init.");
                return;
            }

            AdLog.Info("Launching LevelPlay integration test suite.");
            LevelPlaySdk.LaunchTestSuite();
        }

        // Loud, hard-to-miss console banner explaining why ads are in test mode
        // and how to get test ads at the game's own trigger points.
        private void LogTestModeBanner()
        {
            string reason = Debug.isDebugBuild ? "Development build / Editor" : "forced (TestMode = AlwaysOn)";
            AdLog.Info(
                "\n========================= AUTECH LEVELPLAY: TEST MODE ACTIVE =========================\n" +
                $"Reason: {reason}. Integration test suite ENABLED. DO NOT ship a build in this state.\n" +
                "To get TEST ads at your real in-game trigger points (banner/interstitial/rewarded Show calls),\n" +
                "register THIS device as a test device in the LevelPlay dashboard:\n" +
                "  Dashboard > SDK Networks / Settings > Test Devices  →  add the advertising ID logged below.\n" +
                "LevelPlay has no separate 'test ad unit ids'; test-device registration is what makes your\n" +
                "production ad units serve safe test ads everywhere (including the sample scene).\n" +
                "=====================================================================================");
        }

        // Best-effort log of the device advertising ID (GAID/IDFA) so it can be
        // pasted into the dashboard test-device list. Falls back to pointing at
        // the test suite, whose header also shows the advertising ID.
        private void LogTestDeviceAdvertisingId()
        {
            try
            {
                bool requested = Application.RequestAdvertisingIdentifierAsync(
                    (string advertisingId, bool trackingEnabled, string error) =>
                    {
                        if (!string.IsNullOrEmpty(advertisingId))
                        {
                            AdLog.Info($"*** TEST DEVICE ADVERTISING ID: {advertisingId} *** " +
                                      $"(tracking enabled: {trackingEnabled}). Add it to the LevelPlay dashboard test-device list.");
                        }
                        else
                        {
                            AdLog.Info($"Advertising ID unavailable ({error}). " +
                                      "Launch the test suite — its header shows the advertising ID to register as a test device.");
                        }
                    });

                if (!requested)
                {
                    AdLog.Info("Advertising ID lookup not supported on this platform/Editor. " +
                              "Launch the test suite (its header shows the advertising ID) to register this device.");
                }
            }
            catch (Exception e)
            {
                AdLog.Info($"Advertising ID lookup failed ({e.Message}). " +
                          "Launch the test suite to read the advertising ID and register this device.");
            }
        }

        #endregion

        #region Debug

        public void LogDebugStatus()
        {
            config.LogConfiguration();
            AdLog.Info($"init={isInitialized} showing={isShowingAd} " +
                      $"rewardedReady={IsRewardedReady()} interstitialReady={IsInterstitialReady()} " +
                      $"bannerVisible={IsBannerVisible()} consent={GetConsentType()} att={AttManager.Status}");
        }

        #endregion

        private bool TrySetAdShowing()
        {
            lock (instanceLock)
            {
                if (isShowingAd) return false;
                isShowingAd = true;
                return true;
            }
        }

        private void ClearAdShowing()
        {
            lock (instanceLock)
            {
                isShowingAd = false;
            }
        }
    }
}
#endif // LEVELPLAY_INSTALLED
