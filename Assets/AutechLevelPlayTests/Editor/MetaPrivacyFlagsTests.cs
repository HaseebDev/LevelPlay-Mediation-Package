#if LEVELPLAY_INSTALLED
using Autech.LevelPlay.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Autech.LevelPlay.Tests
{
    /// <summary>
    /// The Meta-only options: hidden without the Meta adapter, and Limited Data
    /// Use sent when the player opted out or declined.
    /// </summary>
    public class MetaPrivacyFlagsTests
    {
        private const string OptOutKey = "Autech.LevelPlay.CcpaOptOut";
        private const string MixedAudienceField = "metaMixedAudience";
        private const string LimitedDataUseField = "metaLimitedDataUse";

        private bool hadOptOut;
        private int savedOptOut;
        private GameObject host;

        [SetUp]
        public void SetUp()
        {
            hadOptOut = PlayerPrefs.HasKey(OptOutKey);
            savedOptOut = PlayerPrefs.GetInt(OptOutKey, 0);
            PlayerPrefs.DeleteKey(OptOutKey);
            host = new GameObject("MetaPrivacyFlagsTests");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
            PlayerPrefs.DeleteKey(OptOutKey);
            if (hadOptOut)
            {
                PlayerPrefs.SetInt(OptOutKey, savedOptOut);
            }
        }

        [TestCase(false, null, false)]
        [TestCase(false, "granted", false)]
        [TestCase(false, "declined", true)]
        [TestCase(true, null, true)]
        [TestCase(true, "granted", true)]
        public void DataUseIsLimitedAfterAnOptOutOrADecline(bool usOptOut, string consent, bool expected)
        {
            Assert.AreEqual(expected, MetaPrivacyFlags.ShouldLimitDataUse(usOptOut, consent));
        }

        [Test]
        public void MixedAudienceUsesTheKeyThatSetCoppaWrites()
        {
            // Any other spelling is stored beside SetCOPPA's "false", which Meta's
            // adapter can then receive last.
            Assert.AreEqual("meta_mixed_audience", MetaPrivacyFlags.MixedAudienceKey);
        }

        [Test]
        public void OptOutIsRememberedOnTheNextLaunch()
        {
            CcpaOptOutStore.Save(true);

            AdsManager nextLaunch = host.AddComponent<AdsManager>();
            nextLaunch.ApplyConfiguration(new AdsManagerSettings());

            Assert.IsTrue(nextLaunch.IsCcpaOptedOut);
        }

        [Test]
        public void OptOutCanBeWithdrawn()
        {
            CcpaOptOutStore.Save(true);
            CcpaOptOutStore.Save(false);

            AdsManager nextLaunch = host.AddComponent<AdsManager>();
            nextLaunch.ApplyConfiguration(new AdsManagerSettings());

            Assert.IsFalse(nextLaunch.IsCcpaOptedOut);
        }

        [Test]
        public void NewBootstrapLimitsDataUseButIsNotMixedAudience()
        {
            AdsManagerSettings settings = host.AddComponent<VerifyLevelPlay>().BuildSettings();

            Assert.IsTrue(settings.MetaLimitedDataUse);
            Assert.IsFalse(settings.MetaMixedAudience);
        }

        [TestCase(MixedAudienceField)]
        [TestCase(LimitedDataUseField)]
        public void MetaOptionsShowOnlyWithTheAdapter(string fieldName)
        {
            SerializedObject serialized = new SerializedObject(host.AddComponent<VerifyLevelPlay>());

            Assert.IsNotNull(serialized.FindProperty(fieldName));
            Assert.IsTrue(MetaInspectorOptions.IsHidden(fieldName, false));
            Assert.IsFalse(MetaInspectorOptions.IsHidden(fieldName, true));
        }

        [Test]
        public void OtherFieldsAreNeverHidden()
        {
            Assert.IsFalse(MetaInspectorOptions.IsHidden("androidAppKey", false));
        }

        [TestCase("Assets/LevelPlay/Editor/ISFacebookAdapterDependencies.xml", true)]
        [TestCase("Assets/LevelPlay/Editor/ISUnityAdsAdapterDependencies.xml", false)]
        [TestCase("Assets/Docs/ISFacebookAdapterDependencies.xml.txt", false)]
        public void AdapterIsRecognisedByItsDependencyFile(string path, bool expected)
        {
            Assert.AreEqual(expected, MetaInspectorOptions.IsAdapterFile(path));
        }
    }
}
#endif // LEVELPLAY_INSTALLED
