#if LEVELPLAY_INSTALLED
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Autech.LevelPlay.Tests
{
    /// <summary>
    /// Bootstraps saved by a version that still had the InMobi CMP. Its toggle was
    /// ON by default and the local one OFF, so reading only the local toggle would
    /// leave those games asking for no consent at all. They must move to the local
    /// form, while a bootstrap saved with both toggles off keeps running none.
    /// </summary>
    public class SavedBootstrapConsentTests
    {
        private const string Folder = "Assets/SavedBootstrapConsentTests";
        private const string BasePath = Folder + "/Base.prefab";
        private const string VariantPath = Folder + "/Variant.prefab";

        // Two unrelated fields the variant overrides, renamed on disk afterwards to
        // the old toggles: this Editor can no longer write those itself.
        private const string InMobiStandIn = "removeAds";
        private const string LocalStandIn = "showBannerOnStart";

        [SetUp]
        public void SetUp()
        {
            AssetDatabase.DeleteAsset(Folder);
            AssetDatabase.CreateFolder("Assets", "SavedBootstrapConsentTests");
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(Folder);
        }

        [TestCase("useInMobiConsent: 1", "useLocalConsent: 0", ConsentProvider.LocalForm)]
        [TestCase("useInMobiConsent: 0", "useLocalConsent: 1", ConsentProvider.LocalForm)]
        [TestCase("useInMobiConsent: 1", "useLocalConsent: 1", ConsentProvider.LocalForm)]
        [TestCase("useInMobiConsent: 0", "useLocalConsent: 0", ConsentProvider.None)]
        [TestCase("", "useLocalConsent: 0", ConsentProvider.LocalForm)]
        [TestCase("", "", ConsentProvider.LocalForm)]
        public void SavedPrefabKeepsAskingUnlessBothWereOff(string inMobiLine, string localLine, ConsentProvider expected)
        {
            CreateOldBase(inMobiLine, localLine);

            Assert.AreEqual(expected, LoadBootstrap(BasePath).BuildSettings().ConsentProvider);
        }

        [TestCase(0, 0, ConsentProvider.None)]
        [TestCase(0, 1, ConsentProvider.LocalForm)]
        [TestCase(1, 0, ConsentProvider.LocalForm)]
        public void SavedOverridesAreReadTheSameWay(int inMobi, int local, ConsentProvider expected)
        {
            CreateOldBase("useInMobiConsent: 1", "useLocalConsent: 0");
            CreateOldVariant(inMobi, local);

            Assert.AreEqual(expected, LoadBootstrap(VariantPath).BuildSettings().ConsentProvider);
        }

        private static void CreateOldBase(string inMobiLine, string localLine)
        {
            GameObject host = new GameObject("Base");
            host.AddComponent<VerifyLevelPlay>();
            PrefabUtility.SaveAsPrefabAsset(host, BasePath);
            Object.DestroyImmediate(host);

            string yaml = File.ReadAllText(BasePath);
            yaml = Regex.Replace(yaml, @"  (useInMobiConsent|legacyConsentOn|useLocalConsent): \d\r?\n", "");
            StringAssert.Contains("  adsEnabled: 1", yaml);
            string oldFields = "";
            if (inMobiLine.Length > 0)
            {
                oldFields += $"  {inMobiLine}\n";
            }

            if (localLine.Length > 0)
            {
                oldFields += $"  {localLine}\n";
            }

            WriteAndImport(BasePath, yaml.Replace("  adsEnabled: 1", $"{oldFields}  adsEnabled: 1"));
        }

        private static void CreateOldVariant(int inMobi, int local)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(BasePath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            SerializedObject serialized = new SerializedObject(instance.GetComponent<VerifyLevelPlay>());
            serialized.FindProperty(InMobiStandIn).boolValue = true;
            serialized.FindProperty(LocalStandIn).boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(instance, VariantPath);
            Object.DestroyImmediate(instance);

            string yaml = File.ReadAllText(VariantPath);
            yaml = RenameOverride(yaml, InMobiStandIn, "useInMobiConsent", inMobi);
            yaml = RenameOverride(yaml, LocalStandIn, "useLocalConsent", local);
            WriteAndImport(VariantPath, yaml);
        }

        private static string RenameOverride(string yaml, string standIn, string oldField, int value)
        {
            Regex pattern = new Regex($@"propertyPath: {standIn}(\r?\n\s+)value: \d");
            Assert.IsTrue(pattern.IsMatch(yaml), standIn);
            return pattern.Replace(yaml, match => $"propertyPath: {oldField}{match.Groups[1].Value}value: {value}");
        }

        private static void WriteAndImport(string path, string yaml)
        {
            File.WriteAllText(path, yaml);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        private static VerifyLevelPlay LoadBootstrap(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            return prefab.GetComponent<VerifyLevelPlay>();
        }
    }
}
#endif // LEVELPLAY_INSTALLED
