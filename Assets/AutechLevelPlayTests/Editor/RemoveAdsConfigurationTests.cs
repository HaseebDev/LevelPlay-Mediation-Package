#if LEVELPLAY_INSTALLED
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Autech.LevelPlay.Tests
{
    /// <summary>
    /// A second VerifyLevelPlay bootstrap (its scene loaded again) applies its
    /// Inspector settings to the AdsManager that survived the load. That must not
    /// overwrite the live Remove Ads state the player paid for.
    /// </summary>
    public class RemoveAdsConfigurationTests
    {
        private const string InitializedField = "isInitialized";
        private const string InitializingField = "isInitializing";

        private GameObject host;
        private AdsManager manager;

        [SetUp]
        public void SetUp()
        {
            // Edit Mode never calls Awake, so this instance touches neither the
            // singleton nor the stored purchase.
            host = new GameObject("RemoveAdsConfigurationTests");
            manager = host.AddComponent<AdsManager>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FirstConfigurationSetsRemoveAds(bool removeAds)
        {
            GetConfiguration().RemoveAds = !removeAds;

            manager.ApplyConfiguration(CreateSettings(removeAds));

            Assert.AreEqual(removeAds, manager.RemoveAds);
        }

        [TestCase(InitializedField)]
        [TestCase(InitializingField)]
        public void RepeatConfigurationKeepsPurchasedRemoveAds(string startedField)
        {
            GetConfiguration().RemoveAds = true;
            MarkStarted(startedField);

            manager.ApplyConfiguration(CreateSettings(false));

            Assert.IsTrue(manager.RemoveAds);
        }

        [TestCase(InitializedField)]
        [TestCase(InitializingField)]
        public void RepeatConfigurationDoesNotGrantRemoveAds(string startedField)
        {
            GetConfiguration().RemoveAds = false;
            MarkStarted(startedField);

            manager.ApplyConfiguration(CreateSettings(true));

            Assert.IsFalse(manager.RemoveAds);
        }

        [Test]
        public void RepeatConfigurationStillAppliesOtherSettings()
        {
            MarkStarted(InitializedField);
            AdsManagerSettings settings = CreateSettings(false);
            settings.BannerPosition = BannerPosition.Top;
            settings.TagForChildDirectedTreatment = true;

            manager.ApplyConfiguration(settings);

            Assert.AreEqual(BannerPosition.Top, GetConfiguration().BannerPosition);
            Assert.IsTrue(GetConfiguration().TagForChildDirectedTreatment);
        }

        private static AdsManagerSettings CreateSettings(bool removeAds)
        {
            return new AdsManagerSettings
            {
                AdsEnabled = true,
                RemoveAds = removeAds
            };
        }

        private AdConfiguration GetConfiguration()
        {
            return (AdConfiguration)GetPrivateField("config").GetValue(manager);
        }

        private void MarkStarted(string fieldName)
        {
            GetPrivateField(fieldName).SetValue(manager, true);
        }

        private static FieldInfo GetPrivateField(string fieldName)
        {
            FieldInfo field = typeof(AdsManager).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"AdsManager.{fieldName} not found.");
            return field;
        }
    }
}
#endif
