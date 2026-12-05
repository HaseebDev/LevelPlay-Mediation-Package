#if UNITY_IOS && LEVELPLAY_INSTALLED
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace Autech.LevelPlay.EditorTools
{
    /// <summary>
    /// Injects the App Tracking Transparency usage description into the built
    /// Xcode project's Info.plist — but ONLY when the project's VerifyLevelPlay
    /// configuration has ads + ATT enabled. Shipping the key in an ad-free build
    /// trips Apple's plist/App-Privacy cross-check ("app contains
    /// NSUserTrackingUsageDescription ... update your App Privacy response")
    /// and blocks review submission. SKAdNetwork ids are NOT handled here:
    /// LevelPlay 8.8.0+ writes SKAdNetworkItems to Info.plist, but only when the
    /// publisher enables the "SKAdNetwork IDs" feature in the LevelPlay Network
    /// Manager — it is opt-in, not automatic. See INSTALL.md for the publisher step.
    /// </summary>
    public static class AttInfoPlistPostprocessor
    {
        private const string UsageDescriptionKey = "NSUserTrackingUsageDescription";

        /// <summary>
        /// Override from another editor script before building if a different
        /// wording is needed; the default matches the previous AdMob setup.
        /// </summary>
        public static string UsageDescription =
            "This identifier will be used to deliver personalized ads and measure ad performance.";

        [PostProcessBuild(45)]
        public static void OnPostProcessBuild(BuildTarget buildTarget, string buildPath)
        {
            if (buildTarget != BuildTarget.iOS) return;

            var plistPath = Path.Combine(buildPath, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);

            if (ShouldInjectAttDescription())
            {
                plist.root.SetString(UsageDescriptionKey, UsageDescription);
                Debug.Log($"[Autech.LevelPlay] {UsageDescriptionKey} written to Info.plist (ads + ATT enabled).");
            }
            else
            {
                if (plist.root.values.Remove(UsageDescriptionKey))
                {
                    Debug.Log($"[Autech.LevelPlay] {UsageDescriptionKey} removed from Info.plist (ads or ATT disabled).");
                }
                else
                {
                    Debug.Log($"[Autech.LevelPlay] {UsageDescriptionKey} not injected (ads or ATT disabled).");
                }
            }

            plist.WriteToFile(plistPath);
        }

        /// <summary>
        /// True when any VerifyLevelPlay prefab has ads enabled AND an ATT prompt
        /// will be shown — either app-side (requestAttAuthorization) or by the
        /// InMobi CMP (cmpShowIdfaPopup, the default). Both need the usage string.
        /// </summary>
        private static bool ShouldInjectAttDescription()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                var bootstrap = prefab.GetComponentInChildren<VerifyLevelPlay>(true);
                if (bootstrap == null) continue;

                var serialized = new SerializedObject(bootstrap);
                var adsEnabled = serialized.FindProperty("adsEnabled");
                var requestAtt = serialized.FindProperty("requestAttAuthorization");
                var cmpIdfa = serialized.FindProperty("cmpShowIdfaPopup");
                var useLocal = serialized.FindProperty("useLocalConsent");
                var useInMobi = serialized.FindProperty("useInMobiConsent");
                var showDialog = serialized.FindProperty("showConsentDialog");
                var pCode = serialized.FindProperty("cmpPCode");

                // The ATT prompt may be presented either by the app (AttManager) OR
                // by the InMobi CMP (cmpShowIdfaPopup). Either path REQUIRES the
                // usage string in Info.plist — without it the ATT prompt crashes at
                // runtime.
                //
                // On the local-consent path the CMP never starts, so cmpShowIdfaPopup
                // triggers nothing and AdsManager presents the prompt itself. Treat
                // local consent as an app-side trigger, and discount the CMP one, so
                // the key is injected when it is genuinely needed and left out when
                // nothing will ever prompt (shipping it unused trips Apple's
                // plist/App-Privacy cross-check).
                //
                // With no consent provider ticked the CMP never starts either, so
                // only requestAttAuthorization can prompt. The local form wins when
                // both toggles are ticked, matching VerifyLevelPlay at runtime.
                //
                // Even on the InMobi path the CMP skips its flow, popup included,
                // when the consent dialog is off or no p-code is set
                // (ConsentManager.InitializeConsentAsync), so neither counts as a
                // CMP trigger.
                bool ads = adsEnabled != null && adsEnabled.boolValue;
                bool localConsent = useLocal != null && useLocal.boolValue;
                bool inMobiConsent = !localConsent && (useInMobi == null || useInMobi.boolValue);
                bool cmpCanStart = (showDialog == null || showDialog.boolValue) && HasCmpPCode(pCode);
                bool attByApp = (requestAtt != null && requestAtt.boolValue) || localConsent;
                bool attByCmp = cmpIdfa != null && cmpIdfa.boolValue && inMobiConsent && cmpCanStart;
                if (ads && (attByApp || attByCmp))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// True when the p-code is set. Mirrors VerifyLevelPlay's normalization,
        /// which accepts the code with or without the leading "p-", so a bare
        /// "p-" counts as empty there and here.
        /// </summary>
        private static bool HasCmpPCode(SerializedProperty pCode)
        {
            if (pCode == null)
            {
                return false;
            }

            string code = pCode.stringValue;
            if (string.IsNullOrEmpty(code))
            {
                return false;
            }

            code = code.Trim();
            if (code.StartsWith("p-"))
            {
                code = code.Substring(2);
            }

            return code.Length > 0;
        }
    }
}
#endif // UNITY_IOS && LEVELPLAY_INSTALLED
