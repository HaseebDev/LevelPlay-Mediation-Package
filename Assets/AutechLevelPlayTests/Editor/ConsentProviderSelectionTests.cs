#if LEVELPLAY_INSTALLED
using System.Collections.Generic;
using Autech.LevelPlay.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Autech.LevelPlay.Tests
{
    /// <summary>
    /// The InMobi and local consent toggles on VerifyLevelPlay: only one can be
    /// on, each one picks the provider that runs, and the Inspector shows only
    /// the fields of the provider that is ticked.
    /// </summary>
    public class ConsentProviderSelectionTests
    {
        private const string UseInMobiConsentField = "useInMobiConsent";
        private const string UseLocalConsentField = "useLocalConsent";
        private const string RequestAttField = "requestAttAuthorization";

        private static readonly string[] InMobiOnlyFields =
        {
            "cmpPCode",
            "cmpShowIdfaPopup"
        };

        private static readonly string[] LocalOnlyFields =
        {
            "defaultChoicesTicked",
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
            UseInMobiConsentField,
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
        public void NewBootstrapRunsInMobiByDefault()
        {
            AdsManagerSettings settings = bootstrap.BuildSettings();

            Assert.AreEqual(ConsentProvider.InMobiCmp, settings.ConsentProvider);
            Assert.IsFalse(settings.UseLocalConsent);
        }

        [Test]
        public void LocalToggleSelectsLocalForm()
        {
            SetToggles(false, true);

            AdsManagerSettings settings = bootstrap.BuildSettings();

            Assert.AreEqual(ConsentProvider.LocalForm, settings.ConsentProvider);
            Assert.IsTrue(settings.UseLocalConsent);
        }

        [Test]
        public void BothTogglesOffSelectsNoProvider()
        {
            SetToggles(false, false);

            AdsManagerSettings settings = bootstrap.BuildSettings();

            Assert.AreEqual(ConsentProvider.None, settings.ConsentProvider);
            Assert.IsFalse(settings.UseLocalConsent);
        }

        [Test]
        public void BothTogglesOnKeepsOnlyTheLocalForm()
        {
            // An instance saved before the InMobi toggle existed loads it as ON.
            SetToggles(true, true);

            bootstrap.ApplySingleConsentProvider();

            SerializedObject readBack = new SerializedObject(bootstrap);
            Assert.IsFalse(readBack.FindProperty(UseInMobiConsentField).boolValue);
            Assert.IsTrue(readBack.FindProperty(UseLocalConsentField).boolValue);
            Assert.AreEqual(ConsentProvider.LocalForm, bootstrap.BuildSettings().ConsentProvider);
        }

        [Test]
        public void TickingBothInTheEditorKeepsOnlyTheLocalForm()
        {
            // No explicit call: OnValidate must run on the edit and apply the rule.
            SetToggles(true, true);

            SerializedObject readBack = new SerializedObject(bootstrap);
            Assert.IsFalse(readBack.FindProperty(UseInMobiConsentField).boolValue);
            Assert.IsTrue(readBack.FindProperty(UseLocalConsentField).boolValue);
        }

        [Test]
        public void NoProviderRoutesNothingToEitherConsentManager()
        {
            // Awake does not run in edit mode, so neither consent manager exists:
            // reaching one would throw.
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
        public void MultiSelectionNeverTicksBothProviders()
        {
            // One InMobi and one local bootstrap selected: ticking either toggle
            // would leave one of them with both ticked, so both are locked.
            Assert.IsTrue(VerifyLevelPlayEditor.IsInMobiToggleLocked(false, true));
            Assert.IsTrue(VerifyLevelPlayEditor.IsLocalToggleLocked(true, false));

            // One InMobi and one bootstrap with no provider: InMobi can be ticked
            // for both, the local form cannot.
            Assert.IsFalse(VerifyLevelPlayEditor.IsInMobiToggleLocked(false, false));
            Assert.IsTrue(VerifyLevelPlayEditor.IsLocalToggleLocked(true, false));
        }

        [Test]
        public void LegacyLocalFlagOnConfigurationKeepsItsMeaning()
        {
            AdConfiguration config = new AdConfiguration();

            config.UseLocalConsent = true;
            Assert.AreEqual(ConsentProvider.LocalForm, config.ConsentProvider);

            config.UseLocalConsent = false;
            Assert.AreEqual(ConsentProvider.InMobiCmp, config.ConsentProvider);

            config.ConsentProvider = ConsentProvider.None;
            config.UseLocalConsent = false;
            Assert.AreEqual(ConsentProvider.None, config.ConsentProvider);
        }

        [TestCase(true, false, ConsentProvider.InMobiCmp)]
        [TestCase(false, true, ConsentProvider.LocalForm)]
        [TestCase(false, false, ConsentProvider.None)]
        [TestCase(true, true, ConsentProvider.LocalForm)]
        public void TogglesResolveToProvider(bool useInMobi, bool useLocal, ConsentProvider expected)
        {
            Assert.AreEqual(expected, VerifyLevelPlay.ResolveConsentProvider(useInMobi, useLocal));
        }

        [Test]
        public void SettingsWrittenBeforeConsentProviderKeepTheirPath()
        {
            AdsManagerSettings legacyInMobi = new AdsManagerSettings();
            AdsManagerSettings legacyLocal = new AdsManagerSettings();
            legacyLocal.UseLocalConsent = true;

            Assert.AreEqual(ConsentProvider.InMobiCmp, AdsManager.ResolveConsentProvider(legacyInMobi));
            Assert.AreEqual(ConsentProvider.LocalForm, AdsManager.ResolveConsentProvider(legacyLocal));
        }

        [TestCase("", "")]
        [TestCase("   ", "")]
        [TestCase("abc123", "abc123")]
        [TestCase("p-abc123", "abc123")]
        [TestCase("  p-abc123  ", "abc123")]
        [TestCase("p-", "")]
        public void PCodeIsTrimmedAndLosesItsPortalPrefix(string entered, string expected)
        {
            SerializedObject serialized = new SerializedObject(bootstrap);
            serialized.FindProperty("cmpPCode").stringValue = entered;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.AreEqual(expected, bootstrap.BuildSettings().CmpPCode);
        }

        [Test]
        public void SettingsCanSelectNoProvider()
        {
            AdsManagerSettings settings = new AdsManagerSettings();
            settings.ConsentProvider = ConsentProvider.None;

            Assert.AreEqual(ConsentProvider.None, AdsManager.ResolveConsentProvider(settings));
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
        public void InMobiOnShowsOnlyInMobiFieldsAndLocksLocal()
        {
            List<string> drawn = DrawnFields(true, false);

            CollectionAssert.IsSubsetOf(InMobiOnlyFields, drawn);
            CollectionAssert.Contains(drawn, RequestAttField);
            AssertNoneDrawn(LocalOnlyFields, drawn);
            Assert.IsFalse(HasNoProviderWarning(true, false));
            Assert.IsTrue(VerifyLevelPlayEditor.IsLocalToggleLocked(true, false));
            Assert.IsFalse(VerifyLevelPlayEditor.IsInMobiToggleLocked(true, false));
        }

        [Test]
        public void LocalOnShowsOnlyLocalFieldsAndLocksInMobi()
        {
            List<string> drawn = DrawnFields(false, true);

            CollectionAssert.IsSubsetOf(LocalOnlyFields, drawn);
            AssertNoneDrawn(InMobiOnlyFields, drawn);
            CollectionAssert.DoesNotContain(drawn, RequestAttField);
            Assert.IsFalse(HasNoProviderWarning(false, true));
            Assert.IsTrue(VerifyLevelPlayEditor.IsInMobiToggleLocked(false, true));
            Assert.IsFalse(VerifyLevelPlayEditor.IsLocalToggleLocked(false, true));
        }

        [Test]
        public void NoProviderWarnsAndUnlocksBothToggles()
        {
            List<string> drawn = DrawnFields(false, false);

            AssertNoneDrawn(InMobiOnlyFields, drawn);
            AssertNoneDrawn(LocalOnlyFields, drawn);
            // The app-side ATT prompt is the only ATT trigger left without a provider.
            CollectionAssert.Contains(drawn, RequestAttField);
            Assert.IsTrue(HasNoProviderWarning(false, false));
            Assert.IsFalse(VerifyLevelPlayEditor.IsInMobiToggleLocked(false, false));
            Assert.IsFalse(VerifyLevelPlayEditor.IsLocalToggleLocked(false, false));
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void TogglesAndSharedFieldsAreAlwaysDrawn(bool inMobiOn, bool localOn)
        {
            List<string> drawn = DrawnFields(inMobiOn, localOn);

            CollectionAssert.IsSubsetOf(AlwaysDrawnFields, drawn);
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
            HashSet<string> reachable = AllDrawnFields();

            CollectionAssert.AreEquivalent(VerifyLevelPlayEditor.ConsentFieldNames, reachable);
        }

        private void SetToggles(bool useInMobi, bool useLocal)
        {
            SerializedObject serialized = new SerializedObject(bootstrap);
            serialized.FindProperty(UseInMobiConsentField).boolValue = useInMobi;
            serialized.FindProperty(UseLocalConsentField).boolValue = useLocal;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static List<string> DrawnFields(bool inMobiOn, bool localOn)
        {
            List<string> drawn = new List<string>();
            foreach (VerifyLevelPlayEditor.ConsentRow row in VerifyLevelPlayEditor.BuildConsentRows(inMobiOn, localOn))
            {
                if (row.Kind == VerifyLevelPlayEditor.ConsentRowKind.Property)
                {
                    drawn.Add(row.PropertyName);
                }
            }

            return drawn;
        }

        private static bool HasNoProviderWarning(bool inMobiOn, bool localOn)
        {
            foreach (VerifyLevelPlayEditor.ConsentRow row in VerifyLevelPlayEditor.BuildConsentRows(inMobiOn, localOn))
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
            all.UnionWith(DrawnFields(true, false));
            all.UnionWith(DrawnFields(false, true));
            all.UnionWith(DrawnFields(false, false));
            all.UnionWith(DrawnFields(true, true));
            return all;
        }

        private static void AssertNoneDrawn(string[] fields, List<string> drawn)
        {
            foreach (string field in fields)
            {
                CollectionAssert.DoesNotContain(drawn, field);
            }
        }
    }
}
#endif // LEVELPLAY_INSTALLED
