using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ZeroOne.LocalizationKit.Editor
{
    /// <summary>Tools → Localization Kit → Set Up Project: the settings asset and a starter sheet. Safe to run again.</summary>
    internal static class ProjectSetup
    {
        private const string StarterSheet =
            "textID,English,Arabic,Status,Context,Notes\n" +
            "menu_play,PLAY,,new,Main menu button,\n" +
            "results_score,Score: {0},,new,Results screen,{0} = points\n";

        [MenuItem(KitPaths.Menu + "Set Up Project", priority = 0)]
        public static void SetUp()
        {
            KitPaths.EnsureFolder(KitPaths.ResourcesFolder);

            if (!File.Exists(KitPaths.DefaultSheet) && KitPaths.LoadSettings() == null)
            {
                File.WriteAllText(KitPaths.DefaultSheet, StarterSheet, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(KitPaths.DefaultSheet);
            }

            LocalizationKitSettings settings = KitPaths.LoadSettings();
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LocalizationKitSettings>();
                AssetDatabase.CreateAsset(settings, KitPaths.SettingsAsset);
                var serialized = new SerializedObject(settings);
                serialized.FindProperty("sheet").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(KitPaths.DefaultSheet);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                Debug.Log($"[LocalizationKit] Created {KitPaths.SettingsAsset} and {KitPaths.DefaultSheet}. " +
                          "Arabic Ready is off: the game stays English until you turn it on.");
            }
            else
            {
                Debug.Log($"[LocalizationKit] Already set up: {AssetDatabase.GetAssetPath(settings)}");
            }

            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }
    }
}
