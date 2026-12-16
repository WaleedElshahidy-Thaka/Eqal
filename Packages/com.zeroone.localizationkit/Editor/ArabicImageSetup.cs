using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ZeroOne.LocalizationKit.Editor
{
    /// <summary>
    /// Tools → Localization Kit → Connect Arabic Images. An Arabic image is named after the sprite it replaces plus
    /// "_AR" ("Next Button_AR.png" for the sprite "Next Button"), anywhere under Assets. For each one this copies the
    /// English art's import settings (9-slice border scaled), then puts a <see cref="LocalizedImage"/> on every UI
    /// Image showing the English sprite, in the enabled build scenes and in every prefab. Safe to run again: new art is
    /// added, existing links updated. Adding art never needs a code change.
    /// </summary>
    internal static class ArabicImageSetup
    {
        public const string Suffix = "_AR";

        [MenuItem(KitPaths.Menu + "Connect Arabic Images", priority = 42)]
        public static void Connect()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Arabic images", "Stop Play mode first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Dictionary<string, Sprite> arabic = ArabicSprites();
            if (arabic.Count == 0)
            {
                EditorUtility.DisplayDialog("Arabic images", $"No images named *{Suffix} under Assets.", "OK");
                return;
            }

            var report = new StringBuilder();
            var found = new HashSet<string>();
            var imported = new HashSet<string>();

            bool Link(Image image, string where)
            {
                Sprite english = image.sprite;
                if (english == null || !arabic.TryGetValue(english.name, out Sprite arabicSprite)) return false;
                found.Add(english.name);
                if (imported.Add(english.name) && MatchImportSettings(english, arabicSprite))
                    arabic[english.name] = arabicSprite = ReloadSprite(arabicSprite);

                LocalizedImage link = image.GetComponent<LocalizedImage>();
                if (link != null && link.ArabicSprite == arabicSprite) return false;
                if (link == null) link = image.gameObject.AddComponent<LocalizedImage>();
                var serialized = new SerializedObject(link);
                serialized.FindProperty("arabicSprite").objectReferenceValue = arabicSprite;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                report.AppendLine($"  {where}: {PathOf(image.transform)} ({english.name})" +
                                  (LocalizedImage.SameProportions(english, arabicSprite) ? "" : " - other proportions, kept"));
                return true;
            }

            // Prefabs first, so scene instances pick the link up from their prefab; base prefabs before variants and
            // nesting prefabs, so those inherit the link instead of adding a second one.
            IEnumerable<string> prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => PrefabUtility.GetPrefabAssetType(AssetDatabase.LoadMainAssetAtPath(p)) == PrefabAssetType.Variant ? 1 : 0)
                .ThenBy(p => AssetDatabase.GetDependencies(p, true).Count(d => d.EndsWith(".prefab")));
            foreach (string path in prefabs)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool changed = false;
                    foreach (Image image in root.GetComponentsInChildren<Image>(true)) changed |= Link(image, path);
                    if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            string startPath = SceneManager.GetActiveScene().path;
            try
            {
                foreach (string scenePath in EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path))
                {
                    Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                    bool changed = false;
                    foreach (Image image in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Image>(true)))
                        changed |= Link(image, scene.name);
                    if (changed) EditorSceneManager.SaveScene(scene);
                }
            }
            finally
            {
                if (!string.IsNullOrEmpty(startPath)) EditorSceneManager.OpenScene(startPath, OpenSceneMode.Single);
            }

            string unused = string.Join(", ", arabic.Keys.Where(k => !found.Contains(k)));
            Debug.Log($"[LocalizationKit] Arabic images: {found.Count} of {arabic.Count} connected." +
                      (report.Length > 0 ? "\n" + report : " Nothing new.") +
                      (unused.Length > 0 ? $"\n  Not used in any prefab or build scene: {unused}" : ""));
        }

        // Arabic sprites by the name of the English sprite they replace.
        private static Dictionary<string, Sprite> ArabicSprites()
        {
            var sprites = new Dictionary<string, Sprite>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                if (!name.EndsWith(Suffix)) continue;
                EnsureSprite(path);
                Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
                if (sprite != null) sprites[name.Substring(0, name.Length - Suffix.Length)] = sprite;
            }
            return sprites;
        }

        private static void EnsureSprite(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer) || importer.textureType == TextureImporterType.Sprite) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }

        // Same texture settings as the English art (compression, filtering, pixels per unit…), with its 9-slice
        // border scaled to the Arabic image's size. True when the import changed.
        private static bool MatchImportSettings(Sprite english, Sprite arabic)
        {
            var from = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(english.texture)) as TextureImporter;
            var to = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(arabic.texture)) as TextureImporter;
            if (from == null || to == null) return false;

            var settings = new TextureImporterSettings();
            from.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteBorder = english.border * (arabic.rect.width / english.rect.width);

            to.SetTextureSettings(settings);
            to.SetPlatformTextureSettings(from.GetDefaultPlatformTextureSettings());
            foreach (string platform in new[] { "Standalone", "Android", "iPhone" })
                to.SetPlatformTextureSettings(from.GetPlatformTextureSettings(platform));
            to.SaveAndReimport();
            return true;
        }

        private static Sprite ReloadSprite(Sprite sprite) =>
            AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(sprite)).OfType<Sprite>().FirstOrDefault() ?? sprite;

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
