using System;
using UnityEngine;

namespace Autech.LevelPlay
{
    /// <summary>
    /// Removes the IAB TCF values that a consent platform in an earlier version of
    /// the game left in native storage. Ad adapters read them from there directly,
    /// so an old "consented" string could override a player who declines in the
    /// local form, with nothing in the log to explain it.
    /// </summary>
    internal static class StaleTcfStorage
    {
        private static readonly string[] Keys =
        {
            "IABTCF_CmpSdkID",
            "IABTCF_CmpSdkVersion",
            "IABTCF_PolicyVersion",
            "IABTCF_gdprApplies",
            "IABTCF_PublisherCC",
            "IABTCF_PurposeOneTreatment",
            "IABTCF_UseNonStandardTexts",
            "IABTCF_TCString",
            "IABTCF_VendorConsents",
            "IABTCF_VendorLegitimateInterests",
            "IABTCF_PurposeConsents",
            "IABTCF_PurposeLegitimateInterests",
            "IABTCF_SpecialFeaturesOptIns",
            "IABTCF_PublisherConsent",
            "IABTCF_PublisherLegitimateInterests",
            "IABTCF_PublisherCustomPurposesConsents",
            "IABTCF_PublisherCustomPurposesLegitimateInterests",
            "IABTCF_AddtlConsent"
        };

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void _RemoveUserDefault(string key);
#endif

        /// <summary>Remove every stored TCF value. Does nothing in the Editor.</summary>
        public static void Clear()
        {
            try
            {
                RemoveKeys();
            }
            catch (Exception e)
            {
                AdLog.Error($"Clearing stored IAB TCF values failed: {e.Message}");
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void RemoveKeys()
        {
            using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject context = activity.Call<AndroidJavaObject>("getApplicationContext"))
            using (AndroidJavaObject preferences = context.Call<AndroidJavaObject>("getSharedPreferences",
                       context.Call<string>("getPackageName") + "_preferences", 0))
            using (AndroidJavaObject editor = preferences.Call<AndroidJavaObject>("edit"))
            {
                foreach (string key in Keys)
                {
                    using (editor.Call<AndroidJavaObject>("remove", key))
                    {
                        // remove() returns the same editor; only the reference is released.
                    }
                }

                editor.Call("apply");
            }

            AdLog.Info("Cleared stored IAB TCF values.");
        }
#elif UNITY_IOS && !UNITY_EDITOR
        private static void RemoveKeys()
        {
            foreach (string key in Keys)
            {
                _RemoveUserDefault(key);
            }

            AdLog.Info("Cleared stored IAB TCF values.");
        }
#else
        private static void RemoveKeys()
        {
            AdLog.Info($"Clearing the {Keys.Length} stored IAB TCF values is a no-op in the Editor.");
        }
#endif
    }
}
