#if LEVELPLAY_INSTALLED
using System;
using UnityEngine;
using Unity.Services.LevelPlay;
using LevelPlaySdk = Unity.Services.LevelPlay.LevelPlay;

namespace Autech.LevelPlay
{
    /// <summary>
    /// Bridges consent into the LevelPlay mediation layer, the LevelPlay
    /// counterpart to the AdMob package's <c>MediationConsentManager</c>.
    ///
    /// Applies the explicit CCPA and COPPA flags, Meta's own flags, and the GDPR
    /// decision the player gave in the local consent form. With no consent provider
    /// selected it sets no GDPR decision, so an app that runs its own consent flow
    /// stays in charge.
    ///
    /// Call AFTER the consent flow and BEFORE <c>LevelPlay.Init</c>.
    /// </summary>
    public class MediationConsentManager
    {
        private readonly AdConfiguration config;
        private readonly LocalConsentManager localConsent;

        public MediationConsentManager(AdConfiguration config, LocalConsentManager localConsent)
        {
            this.config = config;
            this.localConsent = localConsent;
        }

        public void Apply()
        {
            try
            {
                // US Privacy / CCPA "do not sell or share" opt-out.
                LevelPlayPrivacySettings.SetCCPA(config.CcpaOptOut);

                // COPPA: child-directed treatment (separate from GDPR and CCPA).
                LevelPlayPrivacySettings.SetCOPPA(config.TagForChildDirectedTreatment);

                // Must follow SetCOPPA, which sends Meta its own mixed audience value.
                if (config.MetaMixedAudience)
                {
                    MetaPrivacyFlags.ApplyMixedAudience();
                }

                // Meta's adapter ignores SetCCPA, so it gets its own flag.
                ApplyMetaLimitedDataUse();

                if (config.UseLocalConsent)
                {
                    ApplyLocalGdprConsent();

                    // For the networks whose adapters ignore the flag above.
                    ConsentSegment.Apply(localConsent);
                    return;
                }

                AdLog.Info("Mediation consent applied: no consent provider selected, so this package sets " +
                           $"no GDPR decision. ccpaOptOut={config.CcpaOptOut} coppa={config.TagForChildDirectedTreatment}");
            }
            catch (Exception e)
            {
                AdLog.Error($"Failed to apply mediation consent: {e.Message}");
            }
        }

        /// <summary>Send Meta the player's current Limited Data Use state, if the option is on.</summary>
        internal void ApplyMetaLimitedDataUse()
        {
            if (!config.MetaLimitedDataUse)
            {
                return;
            }

            // Answers stored by the form do not count while it is not in use.
            string consentValue = null;
            if (config.UseLocalConsent)
            {
                consentValue = ConsentSegment.ValueFor(localConsent);
            }

            MetaPrivacyFlags.ApplyLimitedDataUse(MetaPrivacyFlags.ShouldLimitDataUse(config.CcpaOptOut, consentValue));
        }

        /// <summary>
        /// Hand the user's personalized-ads decision to LevelPlay, which passes it to
        /// the mediated adapters and includes it in its bid request. What happens next
        /// is up to each network: Unity Ads forwards it to its SDK, while Meta's and
        /// Pangle's adapters do nothing with it and rely on the bid request.
        /// <see cref="ConsentSegment"/> can switch those off for a refusal.
        ///
        /// DO NOT switch this to <c>SetGDPRConsents(Dictionary)</c>. That
        /// per-network map was the 9.4.0 API and 9.5.0 deprecated it again in
        /// favour of the boolean below, so it has a shorter remaining life than
        /// the call it was meant to replace. It also replaces every stored entry
        /// on each call, silently revoking consent for any network missing from
        /// the map, which a package shipped to unknown consumers cannot enumerate.
        ///
        /// From 9.5.0 the correct call is <c>LevelPlayPrivacySettings.SetGDPRConsent(bool)</c>.
        /// On 9.4.x that does not exist yet, so the older global
        /// <c>LevelPlay.SetConsent(bool)</c> is used instead. Both reach the same
        /// native entry point, so the behaviour is identical either way.
        /// </summary>
        private void ApplyLocalGdprConsent()
        {
            // No answer collected means no signal, NOT a refusal. The consent flow
            // may be switched off, or the form may have failed to load. Pushing
            // false here would turn "do not ask" into "the user said no" for every
            // user, and would do it to non-GDPR regions too.
            if (!localConsent.HasStoredConsent)
            {
                AdLog.Info("No local consent answer stored, leaving the GDPR flag untouched " +
                          $"(ccpaOptOut={config.CcpaOptOut} coppa={config.TagForChildDirectedTreatment} still applied).");
                return;
            }

            bool adsGranted = localConsent.AdsGranted;

#if LEVELPLAY_9_5_OR_NEWER
            LevelPlayPrivacySettings.SetGDPRConsent(adsGranted);
#else
#pragma warning disable CS0618
            LevelPlaySdk.SetConsent(adsGranted);
#pragma warning restore CS0618
#endif

            AdLog.Info("Mediation consent applied: " +
                      $"consentType={localConsent.GetConsentType()} (GDPR via local consent, passed to LevelPlay) " +
                      $"ccpaOptOut={config.CcpaOptOut} coppa={config.TagForChildDirectedTreatment}");
        }
    }
}
#endif // LEVELPLAY_INSTALLED
