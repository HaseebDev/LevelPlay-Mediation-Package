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
    /// consent section, which shows the local form's fields only while the form is
    /// on and warns when it is off, and the Meta options, which show only while the
    /// Meta adapter is in the project. Hidden fields keep their values.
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
        private const string UseLocalConsentField = "useLocalConsent";
        private const string LegacyConsentField = "legacyConsentOn";
        private const string LocalToggleLabel = "Use Local Consent";

        // The app-side ATT prompt. Shown only with no provider, where it is the
        // only ATT trigger left. The local form implies it.
        private const string RequestAttField = "requestAttAuthorization";

        private const string NoProviderWarningText =
            "Use Local Consent is off, so the package collects no GDPR consent: no form is shown " +
            "and no decision is passed to the ad networks. Turn it on before shipping to the EEA or UK, " +
            "or collect consent in your own code.";

        private static readonly string[] SharedFields =
        {
            "showConsentDialog",
            "tagForChildDirectedTreatment"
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

        private bool isMetaAdapterInstalled;

        private void OnEnable()
        {
            RefreshMetaAdapter();
            EditorApplication.projectChanged += RefreshMetaAdapter;
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= RefreshMetaAdapter;
        }

        private void RefreshMetaAdapter()
        {
            isMetaAdapterInstalled = MetaInspectorOptions.IsAdapterInstalled();
        }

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

                if (MetaInspectorOptions.IsHidden(iterator.name, isMetaAdapterInstalled))
                {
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
        /// The consent section, top to bottom: the shared fields, the local form's
        /// toggle, then the form's own fields while it is on, or a warning and the
        /// ATT switch while it is off.
        /// </summary>
        internal static List<ConsentRow> BuildConsentRows(bool localOn)
        {
            List<ConsentRow> rows = new List<ConsentRow>();
            AddPropertyRows(rows, SharedFields, 0);
            rows.Add(new ConsentRow(ConsentRowKind.Property, UseLocalConsentField, 0));

            if (localOn)
            {
                AddPropertyRows(rows, LocalFields, 1);
                return rows;
            }

            rows.Add(new ConsentRow(ConsentRowKind.NoProviderWarning, null, 0));
            rows.Add(new ConsentRow(ConsentRowKind.Property, RequestAttField, 0));
            return rows;
        }

        /// <summary>
        /// Turn the local form on or off. The toggle saved before 2.0 also keeps the
        /// form on, so it is cleared here; otherwise unticking would have no effect
        /// on an older bootstrap.
        /// </summary>
        internal static void SetLocalConsent(SerializedObject bootstrap, bool on)
        {
            bootstrap.FindProperty(UseLocalConsentField).boolValue = on;
            bootstrap.FindProperty(LegacyConsentField).boolValue = false;
        }

        private void DrawConsentSection()
        {
            bool onForAny = false;
            bool onForAll = true;
            foreach (Object selected in targets)
            {
                bool isOn = ((VerifyLevelPlay)selected).SelectedConsentProvider == ConsentProvider.LocalForm;
                onForAny |= isOn;
                onForAll &= isOn;
            }

            // A mixed multi-selection counts as on, so the form's fields stay editable.
            foreach (ConsentRow row in BuildConsentRows(onForAny))
            {
                if (row.Kind == ConsentRowKind.NoProviderWarning)
                {
                    EditorGUILayout.HelpBox(NoProviderWarningText, MessageType.Warning);
                    continue;
                }

                SerializedProperty property = serializedObject.FindProperty(row.PropertyName);
                if (row.PropertyName == UseLocalConsentField)
                {
                    DrawLocalToggle(property, onForAny, onForAll);
                    continue;
                }

                EditorGUI.indentLevel += row.Indent;
                EditorGUILayout.PropertyField(property, true);
                EditorGUI.indentLevel -= row.Indent;
            }
        }

        /// <summary>
        /// Shows whether the form actually runs, which on an older bootstrap is not
        /// the same as the stored value. Drawn as a plain toggle rather than a
        /// property: the property's right-click Revert would undo only one of the
        /// two values it stands for.
        /// </summary>
        private void DrawLocalToggle(SerializedProperty property, bool onForAny, bool onForAll)
        {
            GUIContent label = new GUIContent(LocalToggleLabel, property.tooltip);

            EditorGUI.showMixedValue = onForAny && !onForAll;
            EditorGUI.BeginChangeCheck();
            bool on = EditorGUILayout.Toggle(label, onForAll);
            if (EditorGUI.EndChangeCheck())
            {
                SetLocalConsent(serializedObject, on);
            }

            EditorGUI.showMixedValue = false;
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
            names.Add(UseLocalConsentField);
            names.UnionWith(LocalFields);
            names.Add(RequestAttField);
            return names;
        }
    }
}
#endif // LEVELPLAY_INSTALLED
