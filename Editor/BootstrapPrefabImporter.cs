#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Autech.LevelPlay.EditorTools
{
    /// <summary>
    /// Copies the LevelPlayBootstrap prefab from the package's "Prefabs" sample into
    /// Assets/Autech/LevelPlay/Prefabs on the first Editor load after installing, so
    /// a new project has it without a visit to the Samples tab. Does nothing once
    /// that folder exists.
    /// </summary>
    [InitializeOnLoad]
    internal static class BootstrapPrefabImporter
    {
        private const string PackageName = "com.autech.levelplay-mediation";
        private const string ImportPath = "Assets/Autech/LevelPlay/Prefabs";

        static BootstrapPrefabImporter()
        {
            // Defer until the Editor is idle so nothing is imported mid-compile.
            EditorApplication.delayCall += ImportWhenIdle;
        }

        private static void ImportWhenIdle()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += ImportWhenIdle;
                return;
            }

            try
            {
                string source = FindPackagedPrefabs();
                if (source != null && CopyPrefabs(source, ImportPath))
                {
                    AssetDatabase.Refresh();
                    Debug.Log($"[Autech.LevelPlay] Imported {ImportPath}/LevelPlayBootstrap.prefab.");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Autech.LevelPlay] Could not auto-import the Prefabs sample: {e.Message}");
            }
        }

        /// <summary>
        /// Copy the sample folder without its .meta files, so the project's copy gets
        /// its own GUIDs. Returns false, touching nothing, when the source is missing
        /// or the destination already exists.
        /// </summary>
        internal static bool CopyPrefabs(string source, string destination)
        {
            if (Directory.Exists(destination) || !Directory.Exists(source))
            {
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            FileUtil.CopyFileOrDirectory(source, destination);
            foreach (string meta in Directory.GetFiles(destination, "*.meta", SearchOption.AllDirectories))
            {
                File.Delete(meta);
            }

            return true;
        }

        /// <summary>The sample's folder, or null when this is not installed as a package.</summary>
        private static string FindPackagedPrefabs()
        {
            foreach (UnityEditor.PackageManager.PackageInfo package in
                     UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())
            {
                if (package.name == PackageName)
                {
                    return Path.Combine(package.resolvedPath, "Samples~", "Prefabs");
                }
            }

            return null;
        }
    }
}
#endif
