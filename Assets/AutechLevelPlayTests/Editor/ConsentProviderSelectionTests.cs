#if LEVELPLAY_INSTALLED
using System.Collections.Generic;
using Autech.LevelPlay.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Autech.LevelPlay.Tests
{
    /// <summary>
    /// The local consent toggle on VerifyLevelPlay: on by default, off means the
    /// package collects no consent, and the Inspector shows the form's fields
    /// only while it is on.
    /// </summary>
    public class ConsentProviderSelectionTests
    {
        private const string UseLocalConsentField = "useLocalConsent";
        private const string LegacyConsentField = "legacyConsentOn";
        private const string RequestAttField = "requestAttAuthorization";

        private static readonly string[] LocalOnlyFields =
        {
            "consentPolicyVersion",
            "onlyAskWhereGdprApplies",
            "geoLookupUrl",
            "geoLookupTimeoutSeconds",
            "privacyPolicyUrl"
        };

        private static readonly string[] AlwaysDrawnFields =
        {
            "showConsentDialog",
            "tagForChildDirectedTreatment",
            UseLocalConsentField
        };

        private GameObject host;
        private VerifyLevelPlay bootstrap;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("ConsentProviderSelectionTests");
            bootstrap = host.AddComponent<VerifyLevelPlay>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
        }

        [Test]
        public void NewBootstrapRunsTheLocalFormByDefault()
        {
            AdsManagerSettings settings = bootstrap.BuildSettings();

            Assert.AreEqual(ConsentProvider.LocalForm, settings.ConsentProvider);
            Assert.IsTrue(settings.UseLocalConsent);
            Assert.IsTrue(settings.OnlyAskWhereGdprApplies);
        }

        [Test]
        public void TurningTheToggleOffSelectsNoProvider()
        {
            SetLocalConsent(false);

            AdsManagerSettings settings = bootstrap.BuildSettings();

            Assert.AreEqual(ConsentProvider.None, settings.ConsentProvider);
            Assert.IsFalse(settings.UseLocalConsent);
        }

        [Test]
        public void TurningTheToggleBackOnSelectsTheLocalForm()
        {
            SetLocalConsent(false);
            SetLocalConsent(true);

            Assert.AreEqual(ConsentProvider.LocalForm, bootstrap.BuildSettings().ConsentProvider);
        }

        [Test]
        public void OlderBootstrapCanStillBeTurnedOff()
        {
            // As loaded from a file saved with the removed consent path on.
            SerializedObject serialized = new SerializedObject(bootstrap);
            serialized.FindProperty(UseLocalConsentField).boolValue = false;
            serialized.FindProperty(LegacyConsentField).boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(ConsentProvider.LocalForm, bootstrap.BuildSettings().ConsentProvider);

            SetLocalConsent(false);

            Assert.AreEqual(ConsentProvider.None, bootstrap.BuildSettings().ConsentProvider);
        }

        [Test]
        public void NoProviderRoutesNothingToTheConsentManager()
        {
            // Awake does not run in edit mode, so the consent manager does not
            // exist: reaching it would throw.
            GameObject managerHost = new GameObject("NoProviderAdsManager");
            try
            {
                AdsManager manager = managerHost.AddComponent<AdsManager>();
                AdsManagerSettings settings = new AdsManagerSettings();
                settings.AdsEnabled = true;
                settings.ConsentProvider = ConsentProvider.None;
                manager.ApplyConfiguration(settings);

                Assert.IsFalse(manager.ShouldShowPrivacyOptionsButton());
                Assert.IsTrue(manager.CanUserRequestAds());
                Assert.AreEqual("Unknown", manager.GetConsentType());
                Assert.DoesNotThrow(manager.ShowPrivacyOptionsForm);
            }
            finally
            {
                Object.DestroyImmediate(managerHost);
            }
        }

        [Test]
        public void ConfigurationFlagSwitchesBetweenTheFormAndNone()
        {
            AdConfiguration config = new AdConfiguration();
            Assert.AreEqual(ConsentProvider.LocalForm, config.ConsentProvider);

            config.UseLocalConsent = false;
            Assert.AreEqual(ConsentProvider.None, config.ConsentProvider);

            config.UseLocalConsent = true;
            Assert.AreEqual(ConsentProvider.LocalForm, config.ConsentProvider);
        }

        [Test]
        public void SettingsThatNameNoProviderGetTheLocalForm()
        {
            AdsManagerSettings settings = new AdsManagerSettings();

            Assert.AreEqual(ConsentProvider.LocalForm, AdsManager.ResolveConsentProvider(settings));
        }

        [Test]
        public void SettingsCanSelectNoProvider()
        {
            AdsManagerSettings settings = new AdsManagerSettings();
            settings.ConsentProvider = ConsentProvider.None;

            Assert.AreEqual(ConsentProvider.None, AdsManager.ResolveConsentProvider(settings));
        }

        [Test]
        public void SettingsLocalFlagWinsOverNoProvider()
        {
            AdsManagerSettings settings = new AdsManagerSettings();
            settings.ConsentProvider = ConsentProvider.None;
            settings.UseLocalConsent = true;

            Assert.AreEqual(ConsentProvider.LocalForm, AdsManager.ResolveConsentProvider(settings));
        }

        [TestCase(true, true, true, true)]
        [TestCase(false, true, true, false)]
        [TestCase(true, false, true, false)]
        [TestCase(true, true, false, false)]
        public void FormShowsOnlyWithAdsDialogAndProviderOn(bool ads, bool dialog, bool local, bool expected)
        {
            SetFlag("adsEnabled", ads);
            SetFlag("showConsentDialog", dialog);
            SetLocalConsent(local);

            Assert.AreEqual(expected, bootstrap.CanShowConsentForm);
        }

        [TestCase(true, true, false, true)]
        [TestCase(true, false, true, true)]
        [TestCase(true, false, false, false)]
        [TestCase(false, true, true, false)]
        public void AttPromptFollowsTheFormOrTheAppSideSwitch(bool ads, bool local, bool requestAtt, bool expected)
        {
            SetFlag("adsEnabled", ads);
            SetFlag(RequestAttField, requestAtt);
            SetLocalConsent(local);

            Assert.AreEqual(expected, bootstrap.RaisesAttPrompt);
        }

        [Test]
        public void InspectorUsesTheConsentEditor()
        {
            Editor editor = Editor.CreateEditor(bootstrap);
            try
            {
                Assert.IsInstanceOf<VerifyLevelPlayEditor>(editor);
            }
            finally
            {
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void LocalOnShowsTheFormFields()
        {
            List<string> drawn = DrawnFields(true);

            CollectionAssert.IsSubsetOf(LocalOnlyFields, drawn);
            CollectionAssert.DoesNotContain(drawn, RequestAttField);
            Assert.IsFalse(HasNoProviderWarning(true));
        }

        [Test]
        public void LocalOffWarnsAndShowsTheAttSwitch()
        {
            List<string> drawn = DrawnFields(false);

            foreach (string field in LocalOnlyFields)
            {
                CollectionAssert.DoesNotContain(drawn, field);
            }

            // The app-side ATT prompt is the only ATT trigger left without a provider.
            CollectionAssert.Contains(drawn, RequestAttField);
            Assert.IsTrue(HasNoProviderWarning(false));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ToggleAndSharedFieldsAreAlwaysDrawn(bool localOn)
        {
            CollectionAssert.IsSubsetOf(AlwaysDrawnFields, DrawnFields(localOn));
        }

        [Test]
        public void EveryDrawnFieldIsASerializedField()
        {
            SerializedObject serialized = new SerializedObject(bootstrap);
            foreach (string fieldName in AllDrawnFields())
            {
                Assert.IsNotNull(serialized.FindProperty(fieldName), fieldName);
            }
        }

        [Test]
        public void EveryConsentFieldCanBeReached()
        {
            CollectionAssert.AreEquivalent(VerifyLevelPlayEditor.ConsentFieldNames, AllDrawnFields());
        }

        private void SetLocalConsent(bool on)
        {
            SerializedObject serialized = new SerializedObject(bootstrap);
            VerifyLevelPlayEditor.SetLocalConsent(serialized, on);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private void SetFlag(string fieldName, bool value)
        {
            SerializedObject serialized = new SerializedObject(bootstrap);
            serialized.FindProperty(fieldName).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static List<string> DrawnFields(bool localOn)
        {
            List<string> drawn = new List<string>();
            foreach (VerifyLevelPlayEditor.ConsentRow row in VerifyLevelPlayEditor.BuildConsentRows(localOn))
            {
                if (row.Kind == VerifyLevelPlayEditor.ConsentRowKind.Property)
                {
                    drawn.Add(row.PropertyName);
                }
            }

            return drawn;
        }

        private static bool HasNoProviderWarning(bool localOn)
        {
            foreach (VerifyLevelPlayEditor.ConsentRow row in VerifyLevelPlayEditor.BuildConsentRows(localOn))
            {
                if (row.Kind == VerifyLevelPlayEditor.ConsentRowKind.NoProviderWarning)
                {
                    return true;
                }
            }

            return false;
        }

        private static HashSet<string> AllDrawnFields()
        {
            HashSet<string> all = new HashSet<string>();
            all.UnionWith(DrawnFields(true));
            all.UnionWith(DrawnFields(false));
            return all;
        }
    }
}
#endif // LEVELPLAY_INSTALLED
