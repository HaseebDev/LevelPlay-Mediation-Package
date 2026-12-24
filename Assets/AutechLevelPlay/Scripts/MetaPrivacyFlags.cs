#if LEVELPLAY_INSTALLED
using System;
using UnityEngine;
using LevelPlaySdk = Unity.Services.LevelPlay.LevelPlay;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Autech.LevelPlay
{
    /// <summary>
    /// The two privacy flags Meta takes on its own, outside LevelPlay's shared
    /// calls: mixed audience and Limited Data Use. Both must be set before
    /// LevelPlay init, and both do nothing in a build without the Meta adapter.
    /// </summary>
    internal static class MetaPrivacyFlags
    {
        /// <summary>
        /// Must stay lowercase. SetCOPPA stores its own value under this exact key,
        /// and LevelPlay's documented spelling, Meta_Mixed_Audience, is kept as a
        /// second entry that the SetCOPPA one can then override.
        /// </summary>
        internal const string MixedAudienceKey = "meta_mixed_audience";

#if UNITY_ANDROID && !UNITY_EDITOR
        private const string AndroidSettingsClass = "com.facebook.ads.AdSettings";
        private const string LimitedDataUseOption = "LDU";
#endif

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int _autechMetaSetLimitedDataUse(int limited);
#endif

        /// <summary>
        /// True when the player used the US opt-out or declined the consent form, in
        /// any country. An accepted form does not cancel the opt-out.
        /// </summary>
        internal static bool ShouldLimitDataUse(bool usOptOut, string consentValue)
        {
            return usOptOut || consentValue == ConsentSegment.Declined;
        }

        /// <summary>
        /// Tell Meta that the game is played by both children and adults. Call it
        /// after SetCOPPA, which writes the same key.
        /// </summary>
        internal static void ApplyMixedAudience()
        {
            LevelPlaySdk.SetMetaData(MixedAudienceKey, "true");
            AdLog.Info("Meta mixed audience flag sent.");
        }

        /// <summary>
        /// Turn Limited Data Use on or off. No country or state is named, so Meta
        /// works out the location itself. Meta documents the option only for people
        /// in the US states it lists, and does not say what it does with it elsewhere.
        /// </summary>
        internal static void ApplyLimitedDataUse(bool limited)
        {
            try
            {
                if (TrySetLimitedDataUse(limited))
                {
                    AdLog.Info($"Meta Limited Data Use={limited}.");
                    return;
                }

                AdLog.Info("Meta Audience Network not present, Limited Data Use skipped.");
            }
            catch (Exception e)
            {
                AdLog.Warn($"Failed to set Meta Limited Data Use: {e.Message}");
            }
        }

        private static bool TrySetLimitedDataUse(bool limited)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return TrySetOnAndroid(limited);
#elif UNITY_IOS && !UNITY_EDITOR
            int limitedValue = 0;
            if (limited)
            {
                limitedValue = 1;
            }

            return _autechMetaSetLimitedDataUse(limitedValue) == 1;
#else
            return false;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool TrySetOnAndroid(bool limited)
        {
            AndroidJavaClass settings;
            try
            {
                settings = new AndroidJavaClass(AndroidSettingsClass);
            }
            catch (AndroidJavaException)
            {
                // The class is missing when the Meta adapter is not in the build.
                return false;
            }

            using (settings)
            {
                if (limited)
                {
                    // Country 0 and state 0 ask Meta to work out the location.
                    string[] options = { LimitedDataUseOption };
                    settings.CallStatic("setDataProcessingOptions", options, 0, 0);
                    return true;
                }

                // Wrapped so the array is passed as one argument, not spread.
                string[] noOptions = new string[0];
                settings.CallStatic("setDataProcessingOptions", new object[] { noOptions });
                return true;
            }
        }
#endif
    }
}
#endif // LEVELPLAY_INSTALLED
