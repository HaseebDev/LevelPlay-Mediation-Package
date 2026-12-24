#if LEVELPLAY_INSTALLED
using System.IO;
using Autech.LevelPlay.EditorTools;
using NUnit.Framework;

namespace Autech.LevelPlay.Tests
{
    /// <summary>New installs get the bootstrap prefab once, and an existing copy is never touched.</summary>
    public class BootstrapPrefabImporterTests
    {
        private const string PackagedPrefabs = "Samples~/Prefabs";
        private const string PrefabName = "LevelPlayBootstrap.prefab";

        private string root;
        private string destination;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            destination = Path.Combine(root, "Autech", "Prefabs");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }

        [Test]
        public void FirstImportCopiesThePrefabWithoutMetaFiles()
        {
            Assert.IsTrue(BootstrapPrefabImporter.CopyPrefabs(PackagedPrefabs, destination));

            Assert.IsTrue(File.Exists(Path.Combine(destination, PrefabName)));
            Assert.IsEmpty(Directory.GetFiles(destination, "*.meta", SearchOption.AllDirectories));
        }

        [Test]
        public void ExistingFolderIsLeftAlone()
        {
            Directory.CreateDirectory(destination);
            string configured = Path.Combine(destination, PrefabName);
            File.WriteAllText(configured, "configured by the game");

            Assert.IsFalse(BootstrapPrefabImporter.CopyPrefabs(PackagedPrefabs, destination));

            Assert.AreEqual("configured by the game", File.ReadAllText(configured));
        }

        [Test]
        public void MissingSampleCreatesNothing()
        {
            Assert.IsFalse(BootstrapPrefabImporter.CopyPrefabs(Path.Combine(root, "missing"), destination));

            Assert.IsFalse(Directory.Exists(destination));
        }
    }
}
#endif // LEVELPLAY_INSTALLED
