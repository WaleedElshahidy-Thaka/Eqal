using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Thaka.Graphics.Editor
{
    // The cuts a quality level can't hold go into a profile that PresetCuts applies at runtime, one entry per preset.
    static class PresetCutsWriter
    {
        const string ProfileFolder = PresetGenerator.GeneratedFolder + "/Resources";

        public static void Write(PresetContext context)
        {
            var config = context.Config;
            var profile = ScriptableObject.CreateInstance<PresetCutsProfile>();
            bool anyUnlit = false;
            for (int i = 0; i < GraphicsPresets.LevelNames.Length; i++)
            {
                var s = config.For((GraphicsPreset)i);
                anyUnlit |= s.unlitMaterials;
                profile.levels.Add(new PresetCutsProfile.Level
                {
                    levelName = GraphicsPresets.LevelNames[i],
                    unlitMaterials = s.unlitMaterials,
                    disablePointAndSpotLights = s.disablePointAndSpotLights,
                    particleCountScale = s.particleCountScale,
                    skyboxToSolidColor = s.skyboxToSolidColor,
                    fogOff = s.fogOff,
                    noShadowsBelowSize = s.noShadowsBelowSize,
                });
            }

            if (anyUnlit)
            {
                var converter = new MaterialConverter(context);
                foreach (var material in MaterialsInTheBuild())
                {
                    var cheap = converter.GetCheapVersion(material);
                    if (cheap != null)
                        profile.materials.Add(new PresetCutsProfile.MaterialPair { original = material, cheap = cheap });
                }
            }

            if (!AssetDatabase.IsValidFolder(ProfileFolder))
                AssetDatabase.CreateFolder(PresetGenerator.GeneratedFolder, "Resources");
            AssetDatabase.CreateAsset(profile, $"{ProfileFolder}/{PresetCutsProfile.ResourceName}.asset");
        }

        // Only materials the build scenes and Resources folders use, so unused materials don't drag their textures into the build.
        static IEnumerable<Material> MaterialsInTheBuild()
        {
            var roots = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToList();
            roots.AddRange(AssetDatabase.GetAllAssetPaths().Where(p =>
                p.StartsWith("Assets/") && p.Contains("/Resources/") && !p.StartsWith(PresetGenerator.GeneratedFolder) && !AssetDatabase.IsValidFolder(p)));

            foreach (string path in AssetDatabase.GetDependencies(roots.ToArray(), true))
            {
                if (path.StartsWith(PresetGenerator.GeneratedFolder))
                    continue;
                if (AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(Material))
                {
                    yield return AssetDatabase.LoadAssetAtPath<Material>(path);
                }
                else if (AssetImporter.GetAtPath(path) is ModelImporter)
                {
                    foreach (var embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                        yield return embedded;
                }
            }
        }
    }
}
