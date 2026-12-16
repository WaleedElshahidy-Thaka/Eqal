using System.IO;
using UnityEditor;

namespace ZeroOne.LocalizationKit.Editor
{
    /// <summary>Where the kit puts the game's own files, and where the package itself is.</summary>
    internal static class KitPaths
    {
        public const string Menu = "Tools/Localization Kit/";
        public const string ProjectFolder = "Assets/LocalizationKit";
        public const string ResourcesFolder = ProjectFolder + "/Resources";
        public const string SettingsAsset = ResourcesFolder + "/" + LocalizationKitSettings.ResourcesName + ".asset";
        public const string DefaultSheet = ProjectFolder + "/GameLocalization.csv";
        public const string FontsFolder = ProjectFolder + "/Fonts";

        /// <summary>The package folder on disk (works for Git, local and embedded installs).</summary>
        public static string PackageRoot
        {
            get
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(KitPaths).Assembly);
                return info != null ? info.resolvedPath : Path.GetFullPath("Packages/com.zeroone.localizationkit");
            }
        }

        public static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetPath));
        }

        public static LocalizationKitSettings LoadSettings() =>
            AssetDatabase.LoadAssetAtPath<LocalizationKitSettings>(SettingsAsset) ??
            UnityEngine.Resources.Load<LocalizationKitSettings>(LocalizationKitSettings.ResourcesName);
    }
}
