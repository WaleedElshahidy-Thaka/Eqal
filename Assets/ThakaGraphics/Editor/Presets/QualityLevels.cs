using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Thaka.Graphics.Editor
{
    // Reads and rewrites Project Settings > Quality through its serialized form.
    static class QualityLevels
    {
        public const string SettingsPath = "ProjectSettings/QualitySettings.asset";
        public const string Levels = "m_QualitySettings";
        const string PlatformDefaults = "m_PerPlatformDefaultQuality";

        static UnityEngine.Object Settings => SerializedValue.LoadSettings(SettingsPath);

        // The level every preset copies: the named one, or the one PC players get by default.
        public static int FindBase(string name)
        {
            if (!string.IsNullOrWhiteSpace(name))
                return Array.IndexOf(QualitySettings.names, name.Trim());

            var serialized = new SerializedObject(Settings);
            var platforms = serialized.FindProperty(PlatformDefaults);
            for (int i = 0; platforms != null && i < platforms.arraySize; i++)
            {
                var pair = platforms.GetArrayElementAtIndex(i);
                if (pair.FindPropertyRelative("first")?.stringValue == "Standalone")
                {
                    int level = pair.FindPropertyRelative("second").intValue;
                    if (level >= 0 && level < QualitySettings.count)
                        return level;
                }
            }
            return QualitySettings.GetQualityLevel();
        }

        // Every value of the quality settings, in serialization order (an array's size comes before its elements).
        public static List<SavedProperty> Snapshot()
        {
            var saved = new List<SavedProperty>();
            var property = new SerializedObject(Settings).GetIterator();
            bool enterChildren = true;
            while (property.Next(enterChildren))
            {
                // Strings, vectors and references are read whole; only plain structs and arrays are opened.
                enterChildren = property.propertyType == SerializedPropertyType.Generic;
                if (property.propertyPath == "m_ObjectHideFlags")
                    continue;
                string value = SerializedValue.Read(property);
                if (value != null)
                    saved.Add(new SavedProperty { path = property.propertyPath, value = value });
            }
            return saved;
        }

        public static void Restore(List<SavedProperty> saved)
        {
            var serialized = new SerializedObject(Settings);
            foreach (var entry in saved)
            {
                var property = serialized.FindProperty(entry.path);
                if (property != null && SerializedValue.IsSupported(property))
                    SerializedValue.Write(property, entry.value);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // Leaves exactly Very Low, Low, Medium and High, each a copy of the base level changed by its preset's settings,
        // with Medium the default everywhere. pipelines holds each preset's pipeline asset, or nulls for the Built-in pipeline.
        public static void ReplaceWithPresets(int baseIndex, RenderPipelineAsset[] pipelines, PresetContext context)
        {
            var settings = Settings;
            var serialized = new SerializedObject(settings);
            var levels = serialized.FindProperty(Levels);
            for (int i = levels.arraySize - 1; i >= 0; i--)
            {
                if (i != baseIndex)
                    levels.DeleteArrayElementAtIndex(i);
            }
            // Inserting duplicates the element at that index.
            for (int i = 1; i < GraphicsPresets.LevelNames.Length; i++)
                levels.InsertArrayElementAtIndex(0);
            for (int i = 0; i < GraphicsPresets.LevelNames.Length; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("name").stringValue = GraphicsPresets.LevelNames[i];
                level.FindPropertyRelative("excludedTargetPlatforms").ClearArray();
            }

            int medium = (int)GraphicsPreset.Medium;
            serialized.FindProperty("m_CurrentQuality").intValue = medium;
            var platforms = serialized.FindProperty(PlatformDefaults);
            for (int i = 0; i < platforms.arraySize; i++)
                platforms.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = medium;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var editor = new PropertyEditor(settings, context);
            for (int i = 0; i < GraphicsPresets.LevelNames.Length; i++)
                ApplyToLevel(editor, i, pipelines[i], context.Config.For((GraphicsPreset)i));
            editor.Apply();
        }

        static void ApplyToLevel(PropertyEditor p, int index, RenderPipelineAsset pipeline, PresetSettings s)
        {
            string l = $"{Levels}.Array.data[{index}].";
            // URP takes lights, shadows and MSAA from the level's pipeline asset, so these are left alone there,
            // which keeps a level whose settings match the base an exact copy of it.
            if (pipeline == null)
            {
                p.Set(l + "pixelLightCount", s.additionalLights == AdditionalLightsMode.PerPixel ? s.lightsPerObject : 0);
                p.Set(l + "shadows", (int)(!s.shadows ? ShadowQuality.Disable : s.softShadows ? ShadowQuality.All : ShadowQuality.HardOnly));
                p.Set(l + "shadowResolution", (int)ShadowResolutionOf(PresetSettings.PowerOfTwo(s.shadowResolution)));
                p.Set(l + "shadowCascades", s.shadowCascades >= 4 ? 4 : s.shadowCascades >= 2 ? 2 : 1);
                p.Set(l + "shadowDistance", s.shadows ? s.shadowDistance : 0f);
                p.Set(l + "antiAliasing", s.msaa == MsaaSamples.Off ? 0 : (int)s.msaa);
            }
            p.Set(l + "globalTextureMipmapLimit", s.textureMipmapLimit);
            p.Set(l + "anisotropicTextures", (int)s.anisotropicFiltering);
            p.Set(l + "lodBias", s.lodBias);
            // Mesh LOD came in Unity 6.2; older versions just don't have it.
            if (p.Has(l + "meshLodThreshold"))
                p.Set(l + "meshLodThreshold", s.meshLodThreshold);

            if (s.otherQuality == QualityExtremes.Lowest)
            {
                p.Set(l + "shadowmaskMode", (int)ShadowmaskMode.Shadowmask);
                p.Set(l + "skinWeights", (int)SkinWeights.OneBone);
                p.Set(l + "softParticles", false);
                p.Set(l + "softVegetation", false);
                p.Set(l + "realtimeReflectionProbes", false);
                p.Set(l + "billboardsFaceCameraPosition", false);
                p.Set(l + "realtimeGICPUUsage", 25);
                p.Set(l + "enableLODCrossFade", false);
                p.Set(l + "particleRaycastBudget", 4);
            }
            else if (s.otherQuality == QualityExtremes.Highest)
            {
                p.Set(l + "shadowmaskMode", (int)ShadowmaskMode.DistanceShadowmask);
                p.Set(l + "skinWeights", (int)SkinWeights.Unlimited);
                p.Set(l + "softParticles", true);
                p.Set(l + "softVegetation", true);
                p.Set(l + "realtimeReflectionProbes", true);
                p.Set(l + "billboardsFaceCameraPosition", true);
                p.Set(l + "realtimeGICPUUsage", 100);
                p.Set(l + "maximumLODLevel", 0);
                p.Set(l + "enableLODCrossFade", true);
                p.Set(l + "particleRaycastBudget", 4096);
            }

            if (s.terrain == QualityExtremes.Lowest)
            {
                p.Set(l + "terrainQualityOverrides", 255);
                p.Set(l + "terrainPixelError", 200f);
                p.Set(l + "terrainDetailDensityScale", 0f);
                p.Set(l + "terrainBasemapDistance", 0f);
                p.Set(l + "terrainDetailDistance", 0f);
                p.Set(l + "terrainBillboardStart", 5f);
                p.Set(l + "terrainMaxTrees", 0);
            }
            else if (s.terrain == QualityExtremes.Highest)
            {
                p.Set(l + "terrainQualityOverrides", 255);
                p.Set(l + "terrainPixelError", 1f);
                p.Set(l + "terrainDetailDensityScale", 1f);
                p.Set(l + "terrainBasemapDistance", 2000f);
                p.Set(l + "terrainDetailDistance", 250f);
                p.Set(l + "terrainTreeDistance", 5000f);
                p.Set(l + "terrainBillboardStart", 300f);
                p.Set(l + "terrainFadeLength", 20f);
                p.Set(l + "terrainMaxTrees", 2000);
            }

            if (pipeline != null)
                p.Set(l + "customRenderPipeline", pipeline);
        }

        static ShadowResolution ShadowResolutionOf(int size) => size switch
        {
            <= 512 => ShadowResolution.Low,
            <= 1024 => ShadowResolution.Medium,
            <= 2048 => ShadowResolution.High,
            _ => ShadowResolution.VeryHigh,
        };
    }
}
