using System;
using System.IO;
using UnityEngine;

namespace Thaka.Graphics.Editor
{
    // What each preset means for this project. Saved in ProjectSettings so the whole team shares it, and never part of a build.
    public class PresetGeneratorConfig : ScriptableObject
    {
        const string SavePath = "ProjectSettings/ThakaGraphicsPresets.json";

        [Tooltip("Level every preset starts from. Empty = the Standalone default.")]
        public string baseLevel = "";
        [Tooltip("Unlit materials also replace custom and Shader Graph shaders. May break effects.")]
        public bool convertUnknownShaders;

        public PresetSettings veryLow = PresetSettings.DefaultsFor(GraphicsPreset.VeryLow);
        public PresetSettings low = PresetSettings.DefaultsFor(GraphicsPreset.Low);
        public PresetSettings medium = PresetSettings.DefaultsFor(GraphicsPreset.Medium);
        public PresetSettings high = PresetSettings.DefaultsFor(GraphicsPreset.High);

        public PresetSettings For(GraphicsPreset preset) => preset switch
        {
            GraphicsPreset.VeryLow => veryLow,
            GraphicsPreset.Low => low,
            GraphicsPreset.Medium => medium,
            GraphicsPreset.High => high,
            _ => throw new ArgumentOutOfRangeException(nameof(preset)),
        };

        // Medium goes back to the base level's values (see MediumDefaults), the others to the package's defaults.
        public void ResetToDefaults(GraphicsPreset preset)
        {
            var defaults = DefaultsOf(preset);
            switch (preset)
            {
                case GraphicsPreset.VeryLow: veryLow = defaults; break;
                case GraphicsPreset.Low: low = defaults; break;
                case GraphicsPreset.Medium: medium = defaults; break;
                case GraphicsPreset.High: high = defaults; break;
            }
        }

        public static PresetGeneratorConfig Load()
        {
            var config = CreateInstance<PresetGeneratorConfig>();
            config.hideFlags = HideFlags.DontSave;
            string json = File.Exists(SavePath) ? File.ReadAllText(SavePath) : null;
            if (json != null)
                JsonUtility.FromJsonOverwrite(json, config);
            if (json == null || !json.Contains("\"medium\""))
                config.ResetToDefaults(GraphicsPreset.Medium);
            if (json != null && !json.Contains("\"veryLow\""))
                OldConfig.MoveInto(json, config);
            if (json != null && !json.Contains("\"ssao\""))
                config.UseDefaultsForNewSettings();
            return config;
        }

        // Configs saved before SSAO, the GPU Resident Drawer, Mesh LOD and small-object shadows were settings get their defaults.
        void UseDefaultsForNewSettings()
        {
            for (int i = 0; i < GraphicsPresets.LevelNames.Length; i++)
            {
                var preset = (GraphicsPreset)i;
                var defaults = DefaultsOf(preset);
                var s = For(preset);
                s.ssao = defaults.ssao;
                s.gpuResidentDrawer = defaults.gpuResidentDrawer;
                s.meshLodThreshold = defaults.meshLodThreshold;
                s.noShadowsBelowSize = defaults.noShadowsBelowSize;
            }
        }

        PresetSettings DefaultsOf(GraphicsPreset preset) => preset == GraphicsPreset.Medium
            ? PresetSettings.MediumDefaults(BaseLevelReader.Read(QualityLevels.FindBase(baseLevel)))
            : PresetSettings.DefaultsFor(preset);

        public void Save() => File.WriteAllText(SavePath, JsonUtility.ToJson(this, true));

        // The single Low/High options of earlier versions, so a project's tuning survives the update: old Low is Very Low now.
        [Serializable]
        class OldConfig
        {
            public float lowRenderScale = 0.25f;
            public int lowTextureMipmapLimit = 2;
            public bool convertMaterials = true;
            public bool disableRealtimePointAndSpotLights = true;
            public bool skyboxToSolidColor = true;
            public bool fogOff = true;
            public float particleCountScale = 0.25f;
            public float highRenderScale = 1f;
            public MsaaSamples highMsaa = MsaaSamples.X4;
            public int highShadowResolution = 4096;
            public int highAdditionalLightShadowAtlas = 4096;
            public float highShadowDistance = 150f;
            public int highShadowCascades = 4;
            public int highLightsPerObject = 8;
            public float highLodBias = 2f;
            public bool highTerrain = true;

            public static void MoveInto(string json, PresetGeneratorConfig config)
            {
                var old = JsonUtility.FromJson<OldConfig>(json);
                var veryLow = config.veryLow;
                veryLow.renderScale = old.lowRenderScale;
                veryLow.textureMipmapLimit = old.lowTextureMipmapLimit;
                veryLow.unlitMaterials = old.convertMaterials;
                veryLow.disablePointAndSpotLights = old.disableRealtimePointAndSpotLights;
                veryLow.skyboxToSolidColor = old.skyboxToSolidColor;
                veryLow.fogOff = old.fogOff;
                veryLow.particleCountScale = old.particleCountScale;

                var high = config.high;
                high.renderScale = old.highRenderScale;
                high.msaa = old.highMsaa;
                high.shadowResolution = old.highShadowResolution;
                high.additionalLightShadowAtlas = old.highAdditionalLightShadowAtlas;
                high.shadowDistance = old.highShadowDistance;
                high.shadowCascades = old.highShadowCascades;
                high.lightsPerObject = old.highLightsPerObject;
                high.lodBias = old.highLodBias;
                high.terrain = old.highTerrain ? QualityExtremes.Highest : QualityExtremes.Unchanged;
            }
        }
    }
}
