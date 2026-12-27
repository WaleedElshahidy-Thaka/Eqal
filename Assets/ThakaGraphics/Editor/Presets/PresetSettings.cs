using System;
using UnityEngine;

namespace Thaka.Graphics.Editor
{
    public enum MsaaSamples { Off = 1, X2 = 2, X4 = 4, X8 = 8 }

    // Values match URP's own setting.
    public enum AdditionalLightsMode { Off = 0, PerPixel = 1, PerVertex = 2 }

    public enum QualityExtremes { Unchanged, Lowest, Highest }

    public enum SsaoMode { Off, Cheap, Unchanged }

    // What one preset means for this project. Every preset has the same settings, so each is tuned the same way.
    [Serializable]
    public class PresetSettings
    {
        public const string SsaoFeature = "ScreenSpaceAmbientOcclusion";

        [Header("Rendering")]
        [Tooltip("URP only. Below 1 renders fewer pixels; above 1 is supersampling (expensive).")]
        [Range(0.1f, 2f)] public float renderScale = 1f;
        public MsaaSamples msaa = MsaaSamples.Off;
        [Tooltip("URP only.")]
        public bool hdr = true;
        [Tooltip("0 = full, 1 = half, 2 = quarter, 3 = eighth texture resolution.")]
        [Range(0, 3)] public int textureMipmapLimit;
        public AnisotropicFiltering anisotropicFiltering = AnisotropicFiltering.Enable;
        [Tooltip("Below 1 switches to cheaper LODs sooner.")]
        public float lodBias = 1f;
        [Tooltip("Unity 6.2+. Above 1 switches to simpler Mesh LODs sooner. Only models imported with Generate Mesh LODs have them.")]
        [Min(0f)] public float meshLodThreshold = 1f;
        [Tooltip("URP with Forward+ only. Draws repeated meshes as GPU instances, so far fewer draw calls. " +
                 "Generate sets Graphics > BatchRendererGroup Variants to Keep All, which makes builds compile more shaders.")]
        public bool gpuResidentDrawer;

        [Header("Shadows")]
        public bool shadows = true;
        public bool softShadows = true;
        [Tooltip("Power of two, 256-8192.")]
        public int shadowResolution = 2048;
        public float shadowDistance = 50f;
        [Range(1, 4)] public int shadowCascades = 4;

        [Header("Lights")]
        public AdditionalLightsMode additionalLights = AdditionalLightsMode.PerPixel;
        [Range(0, 8)] public int lightsPerObject = 4;
        public bool additionalLightShadows = true;
        [Tooltip("Power of two, 256-8192.")]
        public int additionalLightShadowAtlas = 2048;

        [Header("Renderer (URP)")]
        [Tooltip("Off removes post-processing from every camera.")]
        public bool postProcessing = true;
        [Tooltip("The renderers' SSAO feature. Cheap runs it at half resolution after the opaque objects, from depth only, " +
                 "so it doesn't draw the scene again. Unchanged keeps the base level's.")]
        public SsaoMode ssao = SsaoMode.Unchanged;
        [Tooltip("Turns off every renderer feature (SSAO, decals, custom passes).")]
        public bool disableRenderFeatures;
        [Tooltip("Cameras set to require it themselves, and features that need it, still render it.")]
        public bool disableDepthTexture;
        public bool disableOpaqueTexture;

        [Header("Runtime cuts (scene objects while this preset is active)")]
        [Tooltip("Use unlit copies of lit materials.")]
        public bool unlitMaterials;
        [Tooltip("Cameras clear to their background color instead of drawing the skybox.")]
        public bool skyboxToSolidColor;
        [Tooltip("Realtime ones only; baked lights stay.")]
        public bool disablePointAndSpotLights;
        public bool fogOff;
        [Range(0.05f, 1f)] public float particleCountScale = 1f;
        [Tooltip("Objects smaller than this many meters across stop casting shadows. 0 = off.")]
        [Min(0f)] public float noShadowsBelowSize;

        [Header("Other")]
        [Tooltip("Terrain detail, tree and basemap distances. Unchanged keeps the base level's.")]
        public QualityExtremes terrain = QualityExtremes.Unchanged;
        [Tooltip("Skin weights, soft particles, realtime reflection probes, LOD cross-fade, light cookies, lens flares, color grading, upscaling filter. Unchanged keeps the base level's.")]
        public QualityExtremes otherQuality = QualityExtremes.Unchanged;

        public bool HasRuntimeCuts => unlitMaterials || skyboxToSolidColor || disablePointAndSpotLights || fogOff || particleCountScale < 1f || noShadowsBelowSize > 0f;

        public bool ChangesRenderer => !postProcessing || disableRenderFeatures || otherQuality == QualityExtremes.Lowest;

        public bool ChangesFeature(string featureType) => disableRenderFeatures || ssao != SsaoMode.Unchanged && featureType == SsaoFeature;

        public static int PowerOfTwo(int size) => Mathf.Clamp(Mathf.ClosestPowerOfTwo(size), 256, 8192);

        public static PresetSettings DefaultsFor(GraphicsPreset preset) => preset switch
        {
            GraphicsPreset.VeryLow => VeryLowDefaults(),
            GraphicsPreset.Low => LowDefaults(),
            GraphicsPreset.High => HighDefaults(),
            // Medium's defaults come from the base level; see MediumDefaults.
            _ => new PresetSettings(),
        };

        // The base level's own values, without the two that cost the most draw calls for the least to see: SSAO's
        // depth-normals pass draws every opaque object again, and every shadow cascade draws the shadow casters again.
        public static PresetSettings MediumDefaults(PresetSettings baseLevel)
        {
            baseLevel.ssao = SsaoMode.Off;
            baseLevel.shadowCascades = Mathf.Min(baseLevel.shadowCascades, 2);
            baseLevel.gpuResidentDrawer = true;
            return baseLevel;
        }

        // The cheapest rendering possible. The GPU Resident Drawer stays off: this preset renders with plain Forward.
        static PresetSettings VeryLowDefaults() => new()
        {
            renderScale = 0.25f,
            msaa = MsaaSamples.Off,
            hdr = false,
            textureMipmapLimit = 2,
            anisotropicFiltering = AnisotropicFiltering.Disable,
            lodBias = 0.3f,
            meshLodThreshold = 4f,
            gpuResidentDrawer = false,
            shadows = false,
            softShadows = false,
            shadowResolution = 256,
            shadowDistance = 0f,
            shadowCascades = 1,
            additionalLights = AdditionalLightsMode.Off,
            lightsPerObject = 0,
            additionalLightShadows = false,
            additionalLightShadowAtlas = 256,
            postProcessing = false,
            ssao = SsaoMode.Off,
            disableRenderFeatures = true,
            disableDepthTexture = true,
            disableOpaqueTexture = true,
            unlitMaterials = true,
            skyboxToSolidColor = true,
            disablePointAndSpotLights = true,
            fogOff = true,
            particleCountScale = 0.25f,
            noShadowsBelowSize = 0f,
            terrain = QualityExtremes.Lowest,
            otherQuality = QualityExtremes.Lowest,
        };

        // Between Very Low and Medium: still lit and shadowed, at fewer pixels and with cheaper shadows and lights.
        static PresetSettings LowDefaults() => new()
        {
            renderScale = 0.7f,
            msaa = MsaaSamples.Off,
            hdr = false,
            textureMipmapLimit = 1,
            anisotropicFiltering = AnisotropicFiltering.Disable,
            lodBias = 0.7f,
            meshLodThreshold = 2f,
            gpuResidentDrawer = true,
            shadows = true,
            softShadows = false,
            shadowResolution = 1024,
            shadowDistance = 30f,
            shadowCascades = 1,
            additionalLights = AdditionalLightsMode.PerPixel,
            lightsPerObject = 2,
            additionalLightShadows = false,
            additionalLightShadowAtlas = 512,
            postProcessing = true,
            ssao = SsaoMode.Off,
            disableRenderFeatures = false,
            disableDepthTexture = false,
            disableOpaqueTexture = true,
            unlitMaterials = false,
            skyboxToSolidColor = false,
            disablePointAndSpotLights = false,
            fogOff = false,
            particleCountScale = 0.5f,
            noShadowsBelowSize = 0.5f,
            terrain = QualityExtremes.Unchanged,
            otherQuality = QualityExtremes.Unchanged,
        };

        // The best the pipeline can do.
        static PresetSettings HighDefaults() => new()
        {
            renderScale = 1f,
            msaa = MsaaSamples.X4,
            hdr = true,
            textureMipmapLimit = 0,
            anisotropicFiltering = AnisotropicFiltering.ForceEnable,
            lodBias = 2f,
            meshLodThreshold = 0.5f,
            gpuResidentDrawer = true,
            shadows = true,
            softShadows = true,
            shadowResolution = 4096,
            shadowDistance = 150f,
            shadowCascades = 4,
            additionalLights = AdditionalLightsMode.PerPixel,
            lightsPerObject = 8,
            additionalLightShadows = true,
            additionalLightShadowAtlas = 4096,
            postProcessing = true,
            ssao = SsaoMode.Unchanged,
            terrain = QualityExtremes.Highest,
            otherQuality = QualityExtremes.Highest,
        };
    }
}
