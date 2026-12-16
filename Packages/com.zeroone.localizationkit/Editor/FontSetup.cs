using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ZeroOne.LocalizationKit.Editor
{
    /// <summary>
    /// Tools → Localization Kit → Set Up Arabic Fonts. Copies Tajawal and Noto Sans Arabic (SIL OFL) from the package
    /// into the project, makes dynamic TMP font assets, and adds Tajawal to TMP Settings' fallback list so every
    /// existing label can show Arabic without changing its font. Safe to run again.
    /// </summary>
    /// <remarks>
    /// The font assets live in the project, not the package: package files are read-only and a dynamic font asset
    /// writes its atlas as it meets new letters.
    /// </remarks>
    internal static class FontSetup
    {
        private static readonly string[] FontFiles =
        {
            "Tajawal-Regular.ttf", "Tajawal-Medium.ttf", "Tajawal-Bold.ttf", "Tajawal-ExtraBold.ttf",
            "NotoSansArabic-Medium.ttf", "OFL-Tajawal.txt", "OFL-NotoSansArabic.txt",
        };

        [MenuItem(KitPaths.Menu + "Set Up Arabic Fonts", priority = 1)]
        public static void SetUp()
        {
            if (TMP_Settings.instance == null)
            {
                EditorUtility.DisplayDialog("Arabic fonts",
                    "TextMeshPro's settings are missing. Import them first: Window → TextMeshPro → Import TMP Essential Resources.", "OK");
                return;
            }

            KitPaths.EnsureFolder(KitPaths.FontsFolder);
            string source = Path.Combine(KitPaths.PackageRoot, "Fonts~");
            foreach (string file in FontFiles)
            {
                string target = $"{KitPaths.FontsFolder}/{file}";
                if (!File.Exists(target)) File.Copy(Path.Combine(source, file), target);
            }
            AssetDatabase.Refresh();

            TMP_FontAsset noto = FontAsset("NotoSansArabic-Medium");
            TMP_FontAsset medium = FontAsset("Tajawal-Medium");
            TMP_FontAsset bold = FontAsset("Tajawal-Bold");
            TMP_FontAsset extraBold = FontAsset("Tajawal-ExtraBold");
            foreach (TMP_FontAsset tajawal in new[] { medium, bold, extraBold })
            {
                AddFallback(tajawal.fallbackFontAssetTable, noto, tajawal);
            }

            List<TMP_FontAsset> global = TMP_Settings.fallbackFontAssets;
            if (global == null) TMP_Settings.fallbackFontAssets = global = new List<TMP_FontAsset>();
            AddFallback(global, medium, TMP_Settings.instance);

            AssetDatabase.SaveAssets();
            Debug.Log("[LocalizationKit] Arabic fonts ready in " + KitPaths.FontsFolder +
                      ". Tajawal Medium is a TMP Settings fallback; use Tajawal Bold for titles. " +
                      "If Arabic sits higher than English in a label, copy the English font's Face Info line metrics to Tajawal.");
            EditorGUIUtility.PingObject(medium);
        }

        private static TMP_FontAsset FontAsset(string name)
        {
            string assetPath = $"{KitPaths.FontsFolder}/{name} SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>($"{KitPaths.FontsFolder}/{name}.ttf");
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: true);
            asset.name = $"{name} SDF";
            AssetDatabase.CreateAsset(asset, assetPath);

            // Same sub-assets TMP's own "Create Font Asset" adds, so the asset survives a reimport.
            asset.atlasTextures[0].name = $"{name} Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = $"{name} Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);

            // Glyphs met in Play mode are not kept in the asset, so they don't show up as changes in version control.
            var serialized = new SerializedObject(asset);
            SerializedProperty clear = serialized.FindProperty("m_ClearDynamicDataOnBuild");
            if (clear != null) { clear.boolValue = true; serialized.ApplyModifiedPropertiesWithoutUndo(); }

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void AddFallback(List<TMP_FontAsset> list, TMP_FontAsset fallback, Object owner)
        {
            if (list.Contains(fallback)) return;
            list.Add(fallback);
            EditorUtility.SetDirty(owner);
        }
    }
}
