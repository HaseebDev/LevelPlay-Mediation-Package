#if LEVELPLAY_INSTALLED
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

[assembly: InternalsVisibleTo("Autech.LevelPlay.Tests.Editor")]

namespace Autech.LevelPlay.EditorTools
{
    /// <summary>
    /// Inspector for VerifyLevelPlay. Every field draws as usual except the
    /// consent section, which has one toggle per consent provider. Only one can
    /// be ticked: while one is on the other is locked, and only the ticked
    /// provider's fields are shown. Hidden fields keep their values.
    /// </summary>
    [CustomEditor(typeof(VerifyLevelPlay))]
    [CanEditMultipleObjects]
    public class VerifyLevelPlayEditor : Editor
    {
        internal enum ConsentRowKind
        {
            Property,
            NoProviderWarning
        }

        /// <summary>One line of the consent section: a field, or the no-provider warning.</summary>
        internal readonly struct ConsentRow
        {
            public ConsentRow(ConsentRowKind kind, string propertyName, int indent)
            {
                Kind = kind;
                PropertyName = propertyName;
                Indent = indent;
            }

            public ConsentRowKind Kind { get; }

            public string PropertyName { get; }

            public int Indent { get; }
        }

        private const string ScriptField = "m_Script";
        private const string UseInMobiConsentField = "useInMobiConsent";
        private const string UseLocalConsentField = "useLocalConsent";
        private const string InMobiToggleLabel = "Use InMobi Consent";
        private const string LocalToggleLabel = "Use Local Consent";

        // The app-side ATT prompt. Grouped with InMobi, where it is the legacy
        // alternative to the CMP's popup, and also shown with no provider,
        // where it is the only ATT trigger left. The local form implies it.
        private const string RequestAttField = "requestAttAuthorization";

        private const string NoProviderWarningText =
            "No consent provider is selected, so the package collects no GDPR consent: no form is shown " +
            "and no decision is passed to the ad networks. Tick one before shipping to the EEA or UK, " +
            "or collect consent in your own code.";

        private const string InMobiLockedTooltip =
            "Locked while Use Local Consent is ticked (on any selected object): only one consent provider can run. " +
            "Untick it first.";

        private const string LocalLockedTooltip =
            "Locked while Use InMobi Consent is ticked (on any selected object): only one consent provider can run. " +
            "Untick it first.";

        private static readonly string[] SharedFields =
        {
            "showConsentDialog",
            "tagForChildDirectedTreatment"
        };

        private static readonly string[] InMobiFields =
        {
            "cmpPCode",
            "cmpShowIdfaPopup",
            RequestAttField
        };

        private static readonly string[] LocalFields =
        {
            "defaultChoicesTicked",
            "consentPolicyVersion",
            "onlyAskWhereGdprApplies",
            "geoLookupUrl",
            "geoLookupTimeoutSeconds",
            "privacyPolicyUrl"
        };

        /// <summary>Every field the consent section draws. The generic pass skips them.</summary>
        internal static readonly HashSet<string> ConsentFieldNames = BuildConsentFieldNames();

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty iterator = serializedObject.GetIterator();
            bool enterChildren = true;
            bool consentSectionDrawn = false;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;

                if (ConsentFieldNames.Contains(iterator.name))
                {
                    // Drawn as one block where its first field sits, so its
                    // header stays in place.
                    if (!consentSectionDrawn)
                    {
                        DrawConsentSection();
                        consentSectionDrawn = true;
                    }

                    continue;
                }

                if (iterator.name == ScriptField)
                {
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUILayout.PropertyField(iterator, true);
                    }

                    continue;
                }

                EditorGUILayout.PropertyField(iterator, true);
            }

            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>
        /// The consent section, top to bottom, for the given toggle states: the
        /// shared fields, then each provider toggle followed by its own fields
        /// while it is ticked, then a warning when neither is.
        /// </summary>
        internal static List<ConsentRow> BuildConsentRows(bool inMobiOn, bool localOn)
        {
            List<ConsentRow> rows = new List<ConsentRow>();
            AddPropertyRows(rows, SharedFields, 0);

            rows.Add(new ConsentRow(ConsentRowKind.Property, UseInMobiConsentField, 0));
            if (inMobiOn)
            {
                AddPropertyRows(rows, InMobiFields, 1);
            }

            rows.Add(new ConsentRow(ConsentRowKind.Property, UseLocalConsentField, 0));
            if (localOn)
            {
                AddPropertyRows(rows, LocalFields, 1);
            }

            if (!inMobiOn && !localOn)
            {
                rows.Add(new ConsentRow(ConsentRowKind.NoProviderWarning, null, 0));
                rows.Add(new ConsentRow(ConsentRowKind.Property, RequestAttField, 0));
            }

            return rows;
        }

        /// <summary>
        /// Ticking the InMobi toggle ticks it on every selected bootstrap, so it is
        /// locked while the local form is on for any of them, unless InMobi is
        /// already on for all of them and the click can only untick it. With one
        /// bootstrap selected: locked while the local form is ticked.
        /// </summary>
        internal static bool IsInMobiToggleLocked(bool inMobiOnForAll, bool localOnForAny)
        {
            return localOnForAny && !inMobiOnForAll;
        }

        /// <summary>The local toggle's mirror of <see cref="IsInMobiToggleLocked"/>.</summary>
        internal static bool IsLocalToggleLocked(bool inMobiOnForAny, bool localOnForAll)
        {
            return inMobiOnForAny && !localOnForAll;
        }

        private void DrawConsentSection()
        {
            SerializedProperty useInMobi = serializedObject.FindProperty(UseInMobiConsentField);
            SerializedProperty useLocal = serializedObject.FindProperty(UseLocalConsentField);

            // A mixed multi-selection counts as on for showing fields, so they stay
            // editable, but not for unlocking the other toggle.
            bool inMobiOnForAny = useInMobi.boolValue || useInMobi.hasMultipleDifferentValues;
            bool localOnForAny = useLocal.boolValue || useLocal.hasMultipleDifferentValues;
            bool inMobiOnForAll = useInMobi.boolValue && !useInMobi.hasMultipleDifferentValues;
            bool localOnForAll = useLocal.boolValue && !useLocal.hasMultipleDifferentValues;
            bool inMobiLocked = IsInMobiToggleLocked(inMobiOnForAll, localOnForAny);
            bool localLocked = IsLocalToggleLocked(inMobiOnForAny, localOnForAll);

            foreach (ConsentRow row in BuildConsentRows(inMobiOnForAny, localOnForAny))
            {
                if (row.Kind == ConsentRowKind.NoProviderWarning)
                {
                    EditorGUILayout.HelpBox(NoProviderWarningText, MessageType.Warning);
                    continue;
                }

                SerializedProperty property = serializedObject.FindProperty(row.PropertyName);
                if (property == null)
                {
                    continue;
                }

                DrawConsentRow(row, property, inMobiLocked, localLocked);
            }
        }

        private static void DrawConsentRow(ConsentRow row, SerializedProperty property, bool inMobiLocked, bool localLocked)
        {
            bool locked = false;
            GUIContent label = null;
            if (row.PropertyName == UseInMobiConsentField)
            {
                locked = inMobiLocked;
                label = BuildToggleLabel(InMobiToggleLabel, property, locked, InMobiLockedTooltip);
            }
            else if (row.PropertyName == UseLocalConsentField)
            {
                locked = localLocked;
                label = BuildToggleLabel(LocalToggleLabel, property, locked, LocalLockedTooltip);
            }

            EditorGUI.indentLevel += row.Indent;
            try
            {
                using (new EditorGUI.DisabledScope(locked))
                {
                    EditorGUILayout.PropertyField(property, label, true);
                }
            }
            finally
            {
                EditorGUI.indentLevel -= row.Indent;
            }
        }

        private static GUIContent BuildToggleLabel(string text, SerializedProperty property, bool locked, string lockedTooltip)
        {
            if (locked)
            {
                return new GUIContent(text, lockedTooltip);
            }

            return new GUIContent(text, property.tooltip);
        }

        private static void AddPropertyRows(List<ConsentRow> rows, string[] fields, int indent)
        {
            foreach (string field in fields)
            {
                rows.Add(new ConsentRow(ConsentRowKind.Property, field, indent));
            }
        }

        private static HashSet<string> BuildConsentFieldNames()
        {
            HashSet<string> names = new HashSet<string>();
            names.UnionWith(SharedFields);
            names.Add(UseInMobiConsentField);
            names.UnionWith(InMobiFields);
            names.Add(UseLocalConsentField);
            names.UnionWith(LocalFields);
            return names;
        }
    }
}
#endif // LEVELPLAY_INSTALLED
