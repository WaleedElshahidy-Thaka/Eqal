using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Thaka.Graphics.Editor
{
    // Replaces the project's quality levels with Very Low, Low, Medium and High. Each starts as a copy of the base level
    // (the project's normal graphics) and its URP asset, changed by that preset's settings; the cuts a level can't
    // hold (unlit materials, skybox, lights, fog, particles) are applied at runtime by PresetCuts.
    // The generated assets live in GeneratedFolder and ship with the game; Revert puts the old quality levels back.
    public static class PresetGenerator
    {
        public const string GeneratedFolder = "Assets/ThakaGraphics_Generated";
        const string RecordPath = GeneratedFolder + "/PresetRecord.asset";

        public static PresetRecord LoadRecord() => AssetDatabase.LoadAssetAtPath<PresetRecord>(RecordPath);

        public static bool IsGenerated => LoadRecord() != null;

        public static bool Generate(PresetGeneratorConfig config)
        {
            if (!ReadyToChangeProject())
                return false;
            if (IsGenerated)
                Revert();

            int baseIndex = QualityLevels.FindBase(config.baseLevel);
            if (baseIndex < 0)
            {
                Debug.LogError($"[Thaka Graphics] There's no quality level named \"{config.baseLevel}\" to base the presets on.");
                return false;
            }
            string baseName = QualitySettings.names[baseIndex];
            var basePipeline = RenderPipelineInfo.AssetOfLevel(baseIndex);
            var kind = RenderPipelineInfo.KindOf(basePipeline);
            if (kind == PipelineKind.HighDefinition || kind == PipelineKind.Other)
                Debug.LogWarning($"[Thaka Graphics] {kind} pipeline: presets share the pipeline asset.");

            if (!AssetDatabase.IsValidFolder(GeneratedFolder))
                AssetDatabase.CreateFolder("Assets", Path.GetFileName(GeneratedFolder));
            if (!AssetDatabase.IsValidFolder(GeneratedFolder + "/Materials"))
                AssetDatabase.CreateFolder(GeneratedFolder, "Materials");

            // Saved before anything changes, so whatever happens next can be reverted.
            var record = ScriptableObject.CreateInstance<PresetRecord>();
            record.generatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            record.baseLevel = baseName;
            record.configJson = JsonUtility.ToJson(config);
            record.qualitySettings = QualityLevels.Snapshot();
            bool residentDrawer = kind == PipelineKind.Universal && Enumerable.Range(0, GraphicsPresets.LevelNames.Length).Any(i => config.For((GraphicsPreset)i).gpuResidentDrawer);
            if (residentDrawer)
                record.brgStripping = BrgStripping;
            AssetDatabase.CreateAsset(record, RecordPath);
            AssetDatabase.SaveAssets();

            var context = new PresetContext(config);
            try
            {
                EditorUtility.DisplayProgressBar("Thaka Graphics", "Render pipeline copies", 0.1f);
                var pipelines = new RenderPipelineAsset[GraphicsPresets.LevelNames.Length];
                for (int i = 0; i < pipelines.Length && kind == PipelineKind.Universal; i++)
                    pipelines[i] = UrpPresets.Create(basePipeline, (GraphicsPreset)i, context);

                // The GPU Resident Drawer draws with BatchRendererGroup shader variants, which builds strip by default.
                if (residentDrawer)
                    BrgStripping = KeepAllBrgVariants;

                EditorUtility.DisplayProgressBar("Thaka Graphics", "Quality levels", 0.3f);
                QualityLevels.ReplaceWithPresets(baseIndex, pipelines, context);

                EditorUtility.DisplayProgressBar("Thaka Graphics", "Unlit materials and runtime cuts", 0.5f);
                PresetCutsWriter.Write(context);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"[Thaka Graphics] Generated {string.Join(", ", GraphicsPresets.LevelNames)} from \"{baseName}\". Commit {GeneratedFolder}" +
                      (residentDrawer ? " and ProjectSettings/GraphicsSettings.asset (BatchRendererGroup Variants: Keep All, for the GPU Resident Drawer)." : "."));
            WarnAboutCutoffs();
            return true;
        }

        public static void Revert()
        {
            var record = LoadRecord();
            if (record == null || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            QualityLevels.Restore(record.qualitySettings);
            if (record.brgStripping >= 0)
                BrgStripping = record.brgStripping;
            AssetDatabase.SaveAssets();
            AssetDatabase.DeleteAsset(GeneratedFolder);
            Debug.Log($"[Thaka Graphics] Reverted: the quality levels are back to {string.Join(", ", QualitySettings.names)}.");
        }

        const string GraphicsSettingsPath = "ProjectSettings/GraphicsSettings.asset";
        const int KeepAllBrgVariants = 2;

        static int BrgStripping
        {
            get => new SerializedObject(SerializedValue.LoadSettings(GraphicsSettingsPath)).FindProperty("m_BrgStripping")?.intValue ?? -1;
            set
            {
                var settings = new SerializedObject(SerializedValue.LoadSettings(GraphicsSettingsPath));
                var property = settings.FindProperty("m_BrgStripping");
                if (property == null || value < 0)
                    return;
                property.intValue = value;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void WarnAboutCutoffs()
        {
            var settings = Resources.Load<ThakaGraphicsSettings>(ThakaGraphicsSettings.ResourceName);
            int needed = GraphicsPresets.LevelNames.Length - 1;
            if (settings != null && settings.levelCutoffs.Count > 0 && settings.levelCutoffs.Count != needed)
                Debug.LogWarning($"[Thaka Graphics] Cutoffs need {needed} values (where {string.Join(", ", GraphicsPresets.LevelNames.Skip(1))} start), " +
                                 $"not {settings.levelCutoffs.Count}; the score is split evenly. Fix them in the window's Settings section.", settings);
        }

        static bool ReadyToChangeProject()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[Thaka Graphics] Exit Play mode first.");
                return false;
            }
            return true;
        }
    }
}
