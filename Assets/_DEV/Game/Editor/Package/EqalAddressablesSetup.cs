#if EQAL_AS_PACKAGE
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace Thaka.Eqal.EditorTools
{
    // Puts the game's scenes and networked prefabs in an Addressables group named Eqal, so the Android app ships them,
    // and everything they use, in the game's own Play asset pack. Run it in thaka-android after installing or updating
    // the package. Safe to run again.
    static class EqalAddressablesSetup
    {
        const string PackageRoot = "Packages/com.thaka.eqal";

        [MenuItem("EQAL/Addressables/Set Up EQAL Group")]
        static void SetUp()
        {
            var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            var group = settings.FindGroup(EqalGame.GroupName) ?? settings.CreateGroup(EqalGame.GroupName,
                false, false, true, null, typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));

            // Fusion spawns networked prefabs through its own table, which finds them by their Addressables entries.
            // The package also holds the artists' original arena scenes, which the baked lighting refers to.
            string[] scenes = AssetDatabase.FindAssets("t:SceneAsset", new[] { PackageRoot })
                .Where(guid => EqalGame.SceneNames.Contains(NameOf(guid))).ToArray();
            if (scenes.Length != EqalGame.SceneNames.Length)
                throw new System.Exception($"[EQAL] Found {scenes.Length} of the game's {EqalGame.SceneNames.Length} scenes in {PackageRoot}.");
            string[] prefabs = AssetDatabase.FindAssets("l:FusionPrefab t:Prefab", new[] { PackageRoot });
            foreach (string guid in scenes.Concat(prefabs))
                settings.CreateOrMoveEntry(guid, group, false, false).SetAddress(EqalGame.SceneAddress(NameOf(guid)), false);

            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            AssetDatabase.SaveAssets();

            // Fusion writes how each prefab loads into its config when that imports. An import from before the group
            // existed holds direct references, which would put the robots in the app itself instead of the pack.
            foreach (string guid in AssetDatabase.FindAssets("t:NetworkProjectConfigAsset"))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            Debug.Log($"[EQAL] Addressables group {EqalGame.GroupName}: {scenes.Length} scenes, {prefabs.Length} networked prefabs.");
        }

        static string NameOf(string guid) => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
    }
}
#endif
