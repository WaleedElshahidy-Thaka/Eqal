using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Thaka.Graphics.Editor
{
    class MaterialConverter
    {
        const string UrpUnlit = "Universal Render Pipeline/Unlit";
        const string UrpParticlesUnlit = "Universal Render Pipeline/Particles/Unlit";

        static readonly HashSet<string> LitShaders = new HashSet<string>
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Complex Lit",
            "Universal Render Pipeline/Baked Lit",
            "Universal Render Pipeline/Autodesk Interactive/AutodeskInteractive",
            "Standard",
            "Standard (Specular setup)",
            "Autodesk Interactive",
            "Legacy Shaders/Diffuse",
            "Legacy Shaders/Bumped Diffuse",
            "Legacy Shaders/Specular",
            "Legacy Shaders/Bumped Specular",
            "Mobile/Diffuse",
            "Mobile/Bumped Diffuse",
            "Mobile/Bumped Specular",
        };

        static readonly HashSet<string> ParticleShaders = new HashSet<string>
        {
            "Universal Render Pipeline/Particles/Lit",
            "Universal Render Pipeline/Particles/Simple Lit",
            "Particles/Standard Surface",
        };

        // Shaders that are already cheap or would break if made unlit, even with "convert unknown shaders" on.
        static readonly string[] NeverConvert =
        {
            "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/2D/",
            "Universal Render Pipeline/Terrain/", "Universal Render Pipeline/Nature/", "Unlit/", "Particles/Standard Unlit",
            "UI/", "Sprites/", "TextMeshPro/", "Skybox/", "Hidden/", "Nature/", "GUI/",
        };

        readonly PresetContext context;
        readonly PipelineKind pipeline;
        // Asset paths rather than objects: opening scenes unloads assets and invalidates the references.
        readonly Dictionary<string, string> copyPaths = new Dictionary<string, string>();

        public MaterialConverter(PresetContext context)
        {
            this.context = context;
            pipeline = RenderPipelineInfo.KindOf(RenderPipelineInfo.AssetOfLevel(QualitySettings.GetQualityLevel()));
        }

        public Material GetCheapVersion(Material source)
        {
            if (source == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long localId))
                return null;
            string key = guid + localId;
            if (!copyPaths.TryGetValue(key, out string copyPath))
            {
                var copy = Convert(source);
                copyPath = copy != null ? AssetDatabase.GetAssetPath(copy) : null;
                copyPaths[key] = copyPath;
            }
            return copyPath != null ? AssetDatabase.LoadAssetAtPath<Material>(copyPath) : null;
        }

        Material Convert(Material source)
        {
            string path = AssetDatabase.GetAssetPath(source);
            if (string.IsNullOrEmpty(path) || path.StartsWith(PresetGenerator.GeneratedFolder) || source.shader == null)
                return null;

            var shader = FindTarget(source);
            if (shader == null)
                return null;

            var copy = new Material(source) { name = source.name + "_Unlit" };
            copy.shader = shader;
            CarryOver(source, copy, "_MainTex", "_BaseMap");
            CarryOver(source, copy, "_BaseMap", "_MainTex");
            CarryOver(source, copy, "_Color", "_BaseColor");
            CarryOver(source, copy, "_BaseColor", "_Color");
            copy.renderQueue = source.renderQueue;
            copy.shaderKeywords = Array.FindAll(source.shaderKeywords, k => shader.keywordSpace.FindKeyword(k).isValid);

            AssetDatabase.CreateAsset(copy, context.NewAssetPath("Materials/" + SafeFileName(copy.name) + ".mat"));
            return copy;
        }

        Shader FindTarget(Material source)
        {
            string name = source.shader.name;
            foreach (var prefix in NeverConvert)
            {
                if (name.StartsWith(prefix))
                    return null;
            }

            bool particles = ParticleShaders.Contains(name);
            if (!particles && !LitShaders.Contains(name) && !context.Config.convertUnknownShaders)
                return null;

            switch (pipeline)
            {
                case PipelineKind.Universal:
                    return Shader.Find(particles ? UrpParticlesUnlit : UrpUnlit);
                case PipelineKind.BuiltIn:
                    return Shader.Find(particles ? "Particles/Standard Unlit" : BuiltInUnlit(source));
                default:
                    return null;
            }
        }

        static string BuiltInUnlit(Material source)
        {
            int mode = source.HasProperty("_Mode") ? (int)source.GetFloat("_Mode") : 0;
            if (mode == 1)
                return "Unlit/Transparent Cutout";
            if (mode >= 2)
                return "Unlit/Transparent";
            bool textured = source.HasProperty("_MainTex") && source.GetTexture("_MainTex") != null;
            return textured ? "Unlit/Texture" : "Unlit/Color";
        }

        // Built-in and URP name the same inputs differently.
        static void CarryOver(Material source, Material copy, string from, string to)
        {
            if (!source.HasProperty(from) || source.HasProperty(to) || !copy.HasProperty(to))
                return;
            if (to == "_BaseMap" || to == "_MainTex")
            {
                copy.SetTexture(to, source.GetTexture(from));
                copy.SetTextureScale(to, source.GetTextureScale(from));
                copy.SetTextureOffset(to, source.GetTextureOffset(from));
            }
            else
            {
                copy.SetColor(to, source.GetColor(from));
            }
        }

        static string SafeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }
    }
}
