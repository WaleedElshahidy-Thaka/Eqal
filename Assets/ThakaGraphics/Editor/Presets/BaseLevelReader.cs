using UnityEditor;
using UnityEngine;

namespace Thaka.Graphics.Editor
{
    // Fills a preset's settings from a quality level and its URP asset, so Medium starts out as the project's own graphics.
    static class BaseLevelReader
    {
        public static PresetSettings Read(int level)
        {
            var settings = new PresetSettings();
            if (level < 0 || level >= QualitySettings.count)
                return settings;

            var quality = new SerializedObject(SerializedValue.LoadSettings(QualityLevels.SettingsPath));
            string l = $"{QualityLevels.Levels}.Array.data[{level}].";
            int antiAliasing = Int(quality, l + "antiAliasing", 0);
            var shadowQuality = (ShadowQuality)Int(quality, l + "shadows", (int)ShadowQuality.All);
            int pixelLights = Int(quality, l + "pixelLightCount", 4);

            settings.msaa = ToMsaa(antiAliasing);
            settings.textureMipmapLimit = Mathf.Clamp(Int(quality, l + "globalTextureMipmapLimit", 0), 0, 3);
            settings.anisotropicFiltering = (AnisotropicFiltering)Int(quality, l + "anisotropicTextures", (int)AnisotropicFiltering.Enable);
            settings.lodBias = Float(quality, l + "lodBias", 1f);
            settings.meshLodThreshold = Float(quality, l + "meshLodThreshold", 1f);
            settings.shadows = shadowQuality != ShadowQuality.Disable;
            settings.softShadows = shadowQuality == ShadowQuality.All;
            settings.shadowResolution = ShadowResolutionSize((ShadowResolution)Int(quality, l + "shadowResolution", (int)ShadowResolution.High));
            settings.shadowDistance = Float(quality, l + "shadowDistance", 50f);
            settings.shadowCascades = Mathf.Clamp(Int(quality, l + "shadowCascades", 4), 1, 4);
            settings.additionalLights = pixelLights > 0 ? AdditionalLightsMode.PerPixel : AdditionalLightsMode.PerVertex;
            settings.lightsPerObject = Mathf.Clamp(pixelLights, 0, 8);

            var pipeline = RenderPipelineInfo.AssetOfLevel(level);
            if (RenderPipelineInfo.KindOf(pipeline) == PipelineKind.Universal)
                ReadUrp(new SerializedObject(pipeline), settings);
            return settings;
        }

        static void ReadUrp(SerializedObject urp, PresetSettings settings)
        {
            settings.renderScale = Mathf.Clamp(Float(urp, "m_RenderScale", 1f), 0.1f, 2f);
            settings.msaa = ToMsaa(Int(urp, "m_MSAA", 1));
            settings.hdr = Bool(urp, "m_SupportsHDR", true);
            settings.shadows = Bool(urp, "m_MainLightShadowsSupported", true);
            settings.softShadows = Bool(urp, "m_SoftShadowsSupported", true);
            settings.shadowResolution = PresetSettings.PowerOfTwo(Int(urp, "m_MainLightShadowmapResolution", 2048));
            settings.shadowDistance = Float(urp, "m_ShadowDistance", 50f);
            settings.shadowCascades = Mathf.Clamp(Int(urp, "m_ShadowCascadeCount", 4), 1, 4);
            settings.additionalLights = (AdditionalLightsMode)Mathf.Clamp(Int(urp, "m_AdditionalLightsRenderingMode", 1), 0, 2);
            settings.lightsPerObject = Mathf.Clamp(Int(urp, "m_AdditionalLightsPerObjectLimit", 4), 0, 8);
            settings.additionalLightShadows = Bool(urp, "m_AdditionalLightShadowsSupported", true);
            settings.additionalLightShadowAtlas = PresetSettings.PowerOfTwo(Int(urp, "m_AdditionalLightsShadowmapResolution", 2048));
            settings.postProcessing = AnyRendererHasPostProcessing(urp);
            settings.gpuResidentDrawer = Int(urp, "m_GPUResidentDrawerMode", 0) == 1;
        }

        // Post-processing is on when a renderer keeps its post-process data; one that has none already renders without it.
        static bool AnyRendererHasPostProcessing(SerializedObject urp)
        {
            var renderers = urp.FindProperty("m_RendererDataList");
            for (int i = 0; renderers != null && i < renderers.arraySize; i++)
            {
                var renderer = renderers.GetArrayElementAtIndex(i).objectReferenceValue;
                if (renderer == null)
                    continue;
                var data = new SerializedObject(renderer).FindProperty("postProcessData");
                if (data == null || data.objectReferenceValue != null)
                    return true;
            }
            return renderers == null || renderers.arraySize == 0;
        }

        static MsaaSamples ToMsaa(int samples) => samples switch
        {
            >= 8 => MsaaSamples.X8,
            >= 4 => MsaaSamples.X4,
            >= 2 => MsaaSamples.X2,
            _ => MsaaSamples.Off,
        };

        static int ShadowResolutionSize(ShadowResolution resolution) => resolution switch
        {
            ShadowResolution.Low => 512,
            ShadowResolution.Medium => 1024,
            ShadowResolution.High => 2048,
            _ => 4096,
        };

        static int Int(SerializedObject o, string path, int fallback)
        {
            var p = o.FindProperty(path);
            return p != null && p.propertyType is SerializedPropertyType.Integer or SerializedPropertyType.Enum ? p.intValue : fallback;
        }

        static float Float(SerializedObject o, string path, float fallback)
        {
            var p = o.FindProperty(path);
            return p != null && p.propertyType == SerializedPropertyType.Float ? p.floatValue : fallback;
        }

        static bool Bool(SerializedObject o, string path, bool fallback)
        {
            var p = o.FindProperty(path);
            return p != null && p.propertyType == SerializedPropertyType.Boolean ? p.boolValue : fallback;
        }
    }
}
