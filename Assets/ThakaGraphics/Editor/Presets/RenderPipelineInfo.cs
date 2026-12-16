using UnityEngine;
using UnityEngine.Rendering;

namespace Thaka.Graphics.Editor
{
    enum PipelineKind { BuiltIn, Universal, HighDefinition, Other }

    // Detected by type name so the tool has no compile dependency on any pipeline package.
    static class RenderPipelineInfo
    {
        // The pipeline a quality level renders with: its own asset, or the project default.
        public static RenderPipelineAsset AssetOfLevel(int level)
        {
            var asset = level >= 0 && level < QualitySettings.count ? QualitySettings.GetRenderPipelineAssetAt(level) : null;
            return asset != null ? asset : GraphicsSettings.defaultRenderPipeline;
        }

        public static PipelineKind KindOf(RenderPipelineAsset asset)
        {
            if (asset == null)
                return PipelineKind.BuiltIn;
            switch (asset.GetType().FullName)
            {
                case "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset": return PipelineKind.Universal;
                case "UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset": return PipelineKind.HighDefinition;
                default: return PipelineKind.Other;
            }
        }
    }
}
