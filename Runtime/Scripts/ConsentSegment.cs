#if LEVELPLAY_INSTALLED
using Unity.Services.LevelPlay;
using UnityEngine;
using LevelPlaySdk = Unity.Services.LevelPlay.LevelPlay;

namespace Autech.LevelPlay
{
    /// <summary>
    /// Tells LevelPlay's servers how the player answered the consent form, as a
    /// custom segment property.
    ///
    /// Optional. Some adapters, Meta's included, have no consent handler and rely on
    /// the answer LevelPlay puts in its bid request. To leave such a network out
    /// completely after a refusal, a mediation group in the LevelPlay dashboard can
    /// target this property. Without that rule it changes nothing. The steps are in
    /// INSTALL.md.
    /// </summary>
    public static class ConsentSegment
    {
        /// <summary>The custom property to match in the dashboard. LevelPlay allows letters and digits only.</summary>
        public const string PropertyName = "adsConsent";

        /// <summary>Sent when the player refused personalised ads.</summary>
        public const string Declined = "declined";

        /// <summary>Sent when the player accepted personalised ads.</summary>
        public const string Granted = "granted";

        // The native SDK keeps five custom properties and drops the oldest beyond that.
        private const int MaxCustomProperties = 5;

        private static LevelPlaySegment gameSegment;
        private static string consentValue;

        /// <summary>
        /// Use this instead of <c>LevelPlay.SetSegment</c> when the game has its own
        /// segment data. A direct call would replace the consent property and let the
        /// networks it keeps off back in.
        /// </summary>
        public static void SetGameSegment(LevelPlaySegment segment)
        {
            gameSegment = segment;
            Send();
        }

        internal static void Apply(LocalConsentManager consent)
        {
            consentValue = ValueFor(consent);
            Send();
        }

        /// <summary>
        /// The value to send, or null while there is no answer. A refusal given
        /// against an older policy version still counts; an acceptance does not.
        /// </summary>
        internal static string ValueFor(LocalConsentManager consent)
        {
            bool everAnswered = consent.HasStoredConsent || consent.AnsweredAtUtc.HasValue;
            if (everAnswered && !consent.AdsGranted)
            {
                return Declined;
            }

            if (consent.HasStoredConsent)
            {
                return Granted;
            }

            return null;
        }

        /// <summary>The game's segment with the consent value added, or null when there is nothing to send.</summary>
        internal static LevelPlaySegment Build(LevelPlaySegment segment, string value)
        {
            if (segment == null && value == null)
            {
                return null;
            }

            LevelPlaySegment result = segment;
            if (result == null)
            {
                result = new LevelPlaySegment();
            }

            // Removed first so that it is always the newest entry.
            result.CustomData.Remove(PropertyName);
            if (value != null)
            {
                result.SetCustom(PropertyName, value);
            }

            return result;
        }

        private static void Send()
        {
            LevelPlaySegment segment = Build(gameSegment, consentValue);
            if (segment == null)
            {
                return;
            }

            if (segment.CustomData.Count > MaxCustomProperties)
            {
                AdLog.Warn($"The segment has {segment.CustomData.Count} custom properties and LevelPlay keeps only " +
                           $"{MaxCustomProperties}. Remove some, or '{PropertyName}' may be dropped.");
            }

            LevelPlaySdk.SetSegment(segment);
            AdLog.Info($"LevelPlay segment sent: {PropertyName}={consentValue}.");
        }

        // Statics survive Play Mode when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            gameSegment = null;
            consentValue = null;
        }
    }
}
#endif // LEVELPLAY_INSTALLED
