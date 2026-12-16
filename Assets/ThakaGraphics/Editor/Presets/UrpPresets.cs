using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Thaka.Graphics.Editor
{
    // One copy of the base level's URP asset per preset, changed by that preset's settings. The original stays untouched.
    static class UrpPresets
    {
        public static RenderPipelineAsset Create(RenderPipelineAsset source, GraphicsPreset preset, PresetContext context)
        {
            string suffix = "_" + GraphicsPresets.NameOf(preset).Replace(" ", "");
            var s = context.Config.For(preset);
            var pipeline = CopyAsset(source, suffix, context);
            var p = new PropertyEditor(pipeline, context);
            int shadowMap = PresetSettings.PowerOfTwo(s.shadowResolution);
            int lightAtlas = PresetSettings.PowerOfTwo(s.additionalLightShadowAtlas);

            p.Set("m_RenderScale", s.renderScale);
            p.Set("m_SupportsHDR", s.hdr);
            p.Set("m_MSAA", (int)s.msaa);
            if (s.disableDepthTexture)
                p.Set("m_RequireDepthTexture", false);
            if (s.disableOpaqueTexture)
                p.Set("m_RequireOpaqueTexture", false);

            p.Set("m_MainLightShadowsSupported", s.shadows);
            p.Set("m_MainLightShadowmapResolution", shadowMap);
            p.Set("m_ShadowDistance", s.shadows ? s.shadowDistance : 0f);
            p.Set("m_ShadowCascadeCount", s.shadowCascades);
            p.Set("m_SoftShadowsSupported", s.shadows && s.softShadows);
            p.Set("m_AdditionalLightsRenderingMode", (int)s.additionalLights);
            p.Set("m_AdditionalLightsPerObjectLimit", s.lightsPerObject);
            bool lightShadows = s.additionalLightShadows && s.additionalLights != AdditionalLightsMode.Off;
            p.Set("m_AdditionalLightShadowsSupported", lightShadows);
            if (lightShadows)
            {
                p.Set("m_AdditionalLightsShadowmapResolution", lightAtlas);
                p.Set("m_AdditionalLightsShadowResolutionTierLow", Mathf.Max(128, lightAtlas / 8));
                p.Set("m_AdditionalLightsShadowResolutionTierMedium", Mathf.Max(128, lightAtlas / 4));
                p.Set("m_AdditionalLightsShadowResolutionTierHigh", Mathf.Max(128, lightAtlas / 2));
            }

            if (s.otherQuality == QualityExtremes.Lowest)
                Lowest(p);
            else if (s.otherQuality == QualityExtremes.Highest)
                Highest(p, s);

            if (s.ChangesRenderer)
                CopyRenderers(p, suffix, s, context);

            p.Apply();
            EditorUtility.SetDirty(pipeline);
            return pipeline;
        }

        static void Lowest(PropertyEditor p)
        {
            p.Set("m_UpscalingFilter", 2); // Point
            p.Set("m_SupportsTerrainHoles", false);
            p.Set("m_EnableLODCrossFade", false);
            p.Set("m_ShEvalMode", 1); // per vertex
            p.Set("m_SupportsLightCookies", false);
            p.Set("m_SupportsLightLayers", false);
            p.Set("m_ReflectionProbeBlending", false);
            p.Set("m_ReflectionProbeBoxProjection", false);
            p.Set("m_SupportDataDrivenLensFlare", false);
            p.Set("m_SupportScreenSpaceLensFlare", false);
            p.Set("m_ColorGradingMode", 0); // LDR
            p.Set("m_ColorGradingLutSize", 16);
            p.Set("m_UseFastSRGBLinearConversion", true);
            p.Set("m_UseSRPBatcher", true);
            p.Set("m_VolumeFrameworkUpdateMode", 1); // via scripting
            p.Set("m_DebugLevel", 0);
        }

        static void Highest(PropertyEditor p, PresetSettings s)
        {
            p.Set("m_UpscalingFilter", 0); // automatic
            if (s.hdr)
                p.Set("m_HDRColorBufferPrecision", 1); // 64 bits
            p.Set("m_EnableLODCrossFade", true);
            p.Set("m_ShEvalMode", 3); // per pixel
            p.Set("m_MainLightRenderingMode", 1); // per pixel
            if (s.shadows && s.softShadows)
                p.Set("m_SoftShadowQuality", 3); // high
            p.Set("m_SupportsLightCookies", true);
            p.Set("m_ReflectionProbeBlending", true);
            p.Set("m_ReflectionProbeBoxProjection", true);
            p.Set("m_SupportDataDrivenLensFlare", true);
            p.Set("m_SupportScreenSpaceLensFlare", true);
            p.Set("m_ColorGradingMode", 1); // HDR
            p.Set("m_ColorGradingLutSize", 64);
        }

        // A preset that changes its renderers gets its own copies; the others share the base level's.
        static void CopyRenderers(PropertyEditor p, string suffix, PresetSettings s, PresetContext context)
        {
            var copied = new Dictionary<Object, Object>();
            var renderers = p.SerializedObject.FindProperty("m_RendererDataList");
            if (renderers == null)
            {
                context.WarnMissing(p.SerializedObject.targetObject, "m_RendererDataList");
                return;
            }
            for (int i = 0; i < renderers.arraySize; i++)
            {
                var element = renderers.GetArrayElementAtIndex(i);
                var renderer = element.objectReferenceValue;
                if (renderer == null)
                    continue;
                if (!copied.TryGetValue(renderer, out var copy))
                {
                    copy = CopyAsset(renderer, suffix, context);
                    ChangeRenderer(copy, s, context);
                    copied[renderer] = copy;
                }
                element.objectReferenceValue = copy;
            }
        }

        static void ChangeRenderer(Object renderer, PresetSettings s, PresetContext context)
        {
            var p = new PropertyEditor(renderer, context);
            if (s.otherQuality == QualityExtremes.Lowest && renderer.GetType().Name == "UniversalRendererData")
            {
                p.Set("m_RenderingMode", 0); // Forward
                p.Set("m_DepthPrimingMode", 0);
                p.Set("m_IntermediateTextureMode", 0); // Auto
                p.Set("m_ShadowTransparentReceive", false);
            }
            // No post-process data turns post-processing off for every camera using this renderer.
            if (!s.postProcessing)
                p.Set("postProcessData", (Object)null);

            var features = p.SerializedObject.FindProperty("m_RendererFeatures");
            if (s.disableRenderFeatures && features != null)
            {
                for (int i = 0; i < features.arraySize; i++)
                {
                    var feature = features.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (feature == null)
                        continue;
                    var f = new PropertyEditor(feature, context);
                    f.Set("m_Active", false);
                    f.Apply();
                    EditorUtility.SetDirty(feature);
                }
            }

            p.Apply();
            EditorUtility.SetDirty(renderer);
        }

        static T CopyAsset<T>(T source, string suffix, PresetContext context) where T : Object
        {
            string sourcePath = AssetDatabase.GetAssetPath(source);
            string copyPath = context.NewAssetPath(Path.GetFileNameWithoutExtension(sourcePath) + suffix + Path.GetExtension(sourcePath));
            if (!AssetDatabase.CopyAsset(sourcePath, copyPath))
                throw new IOException($"Could not copy {sourcePath} to {copyPath}");
            return AssetDatabase.LoadAssetAtPath<T>(copyPath);
        }
    }
}
