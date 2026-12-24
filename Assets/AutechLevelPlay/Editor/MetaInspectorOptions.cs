using System;
using System.IO;
using UnityEditor;

namespace Autech.LevelPlay.EditorTools
{
    /// <summary>
    /// Decides whether the bootstrap Inspector shows the Meta-only options. They
    /// are shown only while LevelPlay's Meta adapter is in the project.
    /// </summary>
    internal static class MetaInspectorOptions
    {
        // LevelPlay's Network Manager writes this file when it installs the adapter.
        private const string AdapterFileName = "ISFacebookAdapterDependencies";
        private const string AdapterFileExtension = ".xml";

        private static readonly string[] MetaFields =
        {
            "metaMixedAudience",
            "metaLimitedDataUse"
        };

        internal static bool IsAdapterInstalled()
        {
            foreach (string guid in AssetDatabase.FindAssets(AdapterFileName))
            {
                if (IsAdapterFile(AssetDatabase.GUIDToAssetPath(guid)))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool IsAdapterFile(string assetPath)
        {
            string fileName = Path.GetFileName(assetPath);
            return string.Equals(fileName, AdapterFileName + AdapterFileExtension, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsHidden(string fieldName, bool adapterInstalled)
        {
            if (adapterInstalled)
            {
                return false;
            }

            return Array.IndexOf(MetaFields, fieldName) >= 0;
        }
    }
}
