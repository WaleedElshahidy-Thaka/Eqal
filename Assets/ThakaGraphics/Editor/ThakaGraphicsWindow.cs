using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Thaka.Graphics.Editor
{
    public partial class ThakaGraphicsWindow : EditorWindow
    {
        const string ReportsFolderPref = "Thaka.Graphics.ReportsFolder";
        const string SettingsAssetPath = "Assets/ThakaGraphicsSettings/Resources/" + ThakaGraphicsSettings.ResourceName + ".asset";

        PresetGeneratorConfig config;
        Label presetStatus;
        Button generateButton;
        Button revertButton;
        VisualElement machineBox;
        VisualElement settingsBox;
        VisualElement calibrationBox;
        Recommendation detected;
        readonly List<CutoffSuggester.Machine> machines = new();
        readonly List<string> loadErrors = new();

        [MenuItem("Tools/Thaka Graphics/Graphics Settings Window", priority = 0)]
        static void Open() => GetWindow<ThakaGraphicsWindow>("Thaka Graphics");

        static string ReportsFolder
        {
            get => EditorPrefs.GetString(ReportsFolderPref, Path.GetFullPath("CalibrationReports"));
            set => EditorPrefs.SetString(ReportsFolderPref, value);
        }

        void OnEnable()
        {
            config = PresetGeneratorConfig.Load();
            CalibrationRunner.Finished += OnCalibrationFinished;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        void OnDisable()
        {
            CalibrationRunner.Finished -= OnCalibrationFinished;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            if (config != null)
                DestroyImmediate(config);
        }

        void OnFocus() => Refresh();

        void OnPlayModeChanged(PlayModeStateChange _) => Refresh();

        void OnCalibrationFinished(CalibrationReport report, string path)
        {
            LoadReports();
            Refresh();
        }

        void CreateGUI()
        {
            var scroll = new ScrollView();
            scroll.style.paddingLeft = scroll.style.paddingRight = 8;
            scroll.style.paddingTop = scroll.style.paddingBottom = 8;
            rootVisualElement.Add(scroll);

            scroll.Add(new Button(OpenGuide) { text = "Open guide" });
            CreatePresetsSection(Section(scroll, "Presets"));
            AddMenuSection(scroll);
            machineBox = Section(scroll, "This machine");
            settingsBox = Section(scroll, "Settings");
            calibrationBox = Section(scroll, "Calibration");
            var exportBox = Section(scroll, "Export");
            exportBox.Add(Text("Package folder only. Project settings and generated assets stay out."));
            exportBox.Add(new Button(Export) { text = "Export .unitypackage…" });

            LoadReports();
            Refresh();
        }

        void CreatePresetsSection(VisualElement box)
        {
            box.Add(Text("Replaces the quality levels with Very Low, Low, Medium and High, each a copy of the base level changed by its " +
                         $"settings below. Medium starts with the base level's own values, without SSAO, with at most 2 shadow cascades and with the GPU Resident Drawer. Commit {PresetGenerator.GeneratedFolder}."));
            presetStatus = Bold("");
            box.Add(presetStatus);

            var serializedConfig = new SerializedObject(config);
            var fields = new VisualElement();
            fields.Add(new PropertyField(serializedConfig.FindProperty(nameof(PresetGeneratorConfig.baseLevel))));
            fields.Add(new PropertyField(serializedConfig.FindProperty(nameof(PresetGeneratorConfig.convertUnknownShaders))));
            foreach (var preset in new[] { GraphicsPreset.VeryLow, GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High })
                fields.Add(PresetFoldout(serializedConfig, preset));
            fields.Bind(serializedConfig);
            fields.TrackSerializedObjectValue(serializedConfig, _ => config.Save());
            box.Add(fields);

            generateButton = new Button(OnGenerate) { style = { height = 26 } };
            revertButton = new Button(OnRevert) { text = "Revert", style = { height = 26 } };
            box.Add(Row(generateButton, revertButton));
        }

        Foldout PresetFoldout(SerializedObject serializedConfig, GraphicsPreset preset)
        {
            var foldout = new Foldout { text = GraphicsPresets.NameOf(preset), value = false };
            foldout.style.marginTop = 4;
            var property = serializedConfig.FindProperty(PresetFieldName(preset));
            var end = property.GetEndProperty();
            var child = property.Copy();
            for (bool more = child.NextVisible(true); more && !SerializedProperty.EqualContents(child, end); more = child.NextVisible(false))
                foldout.Add(new PropertyField(child.Copy()));

            bool medium = preset == GraphicsPreset.Medium;
            foldout.Add(new Button(() =>
            {
                config.ResetToDefaults(preset);
                serializedConfig.Update();
                config.Save();
            })
            {
                text = medium ? "Read from base level" : "Reset to defaults",
                tooltip = medium ? "Sets Medium to the base level's current values." : null,
            });
            return foldout;
        }

        static string PresetFieldName(GraphicsPreset preset) => preset switch
        {
            GraphicsPreset.VeryLow => nameof(PresetGeneratorConfig.veryLow),
            GraphicsPreset.Low => nameof(PresetGeneratorConfig.low),
            GraphicsPreset.Medium => nameof(PresetGeneratorConfig.medium),
            _ => nameof(PresetGeneratorConfig.high),
        };

        // Filled in by the Menu UI part when uGUI is installed.
        partial void AddMenuSection(VisualElement parent);
        partial void RefreshMenu();

        void Refresh()
        {
            if (machineBox == null)
                return;
            RefreshPresets();
            RefreshMenu();
            RefreshMachine();
            RefreshSettings();
            RefreshCalibration();
        }

        void RefreshPresets()
        {
            var record = PresetGenerator.LoadRecord();
            string levels = string.Join(", ", QualitySettings.names);
            presetStatus.text = record == null ? $"Not generated: {levels}"
                : GraphicsPresets.AreGenerated ? $"Generated {record.generatedAt} from \"{record.baseLevel}\": {levels}"
                : $"Generated by an older version ({levels}). Regenerate to get {string.Join(", ", GraphicsPresets.LevelNames)}.";
            generateButton.text = record != null ? "Regenerate" : "Generate presets";
            revertButton.SetEnabled(record != null);
            generateButton.SetEnabled(!EditorApplication.isPlaying);
        }

        void OnGenerate()
        {
            string message = PresetGenerator.IsGenerated
                ? "Regenerate the presets with these options?"
                : $"Replace {string.Join(", ", QualitySettings.names)} with {string.Join(", ", GraphicsPresets.LevelNames)}? Medium becomes the default everywhere.";
            if (!EditorUtility.DisplayDialog("Thaka Graphics", message, "Generate", "Cancel"))
                return;
            PresetGenerator.Generate(config);
            detected = null;
            Refresh();
        }

        void OnRevert()
        {
            if (!EditorUtility.DisplayDialog("Thaka Graphics", "Restore the old quality levels and delete the generated assets?", "Revert", "Cancel"))
                return;
            PresetGenerator.Revert();
            detected = null;
            Refresh();
        }

        void RefreshMachine()
        {
            machineBox.Clear();
            if (detected == null)
            {
                machineBox.Add(Text("Detect reads the hardware and runs the GPU test (~1 s)."));
            }
            else
            {
                var hardware = detected.Hardware;
                machineBox.Add(Text($"GPU: {hardware.gpuName} ({hardware.graphicsApi}), {hardware.videoMemoryMB} MB" +
                                    (hardware.IsIntegratedGpu() ? ", integrated" : "")));
                machineBox.Add(Text($"CPU: {hardware.cpuName}, {hardware.cpuThreads} threads.  RAM: {hardware.systemMemoryMB} MB" +
                                    (hardware.onBattery ? ", on battery" : "")));
                machineBox.Add(Text(detected.GpuTestPasses > 0f
                    ? $"GPU test: {detected.GpuTestPasses:0.0} passes per frame"
                    : "GPU test: didn't run"));
                machineBox.Add(Bold($"Score {detected.Score:0.00}, limited by {detected.LimitedBy}  →  {detected.LevelName}"));
            }

            machineBox.Add(Row(
                new Button(() => { detected = Recommender.Detect(true); Refresh(); }) { text = "Detect" },
                new Button(() => { Recommender.ForgetSavedResults(); detected = null; Refresh(); })
                    { text = "Forget saved results", tooltip = "Clears the saved GPU test and Auto's lowering." },
                new Button(GraphicsOptions.ClearSaved)
                    { text = "Forget menu choices", tooltip = "Clears the saved preset, resolution and FPS limit." }));
        }

        void RefreshSettings()
        {
            settingsBox.Clear();
            var asset = Resources.Load<ThakaGraphicsSettings>(ThakaGraphicsSettings.ResourceName);
            if (asset == null)
            {
                settingsBox.Add(Text("Using defaults."));
                settingsBox.Add(new Button(CreateSettings) { text = "Create settings asset" });
                return;
            }

            var field = new ObjectField("Asset") { objectType = typeof(ThakaGraphicsSettings), value = asset };
            field.SetEnabled(false);
            settingsBox.Add(field);

            var inspector = new InspectorElement(asset);
            inspector.TrackSerializedObjectValue(new SerializedObject(asset), _ => { detected = null; RefreshMachine(); });
            settingsBox.Add(inspector);
        }

        void RefreshCalibration()
        {
            calibrationBox.Clear();
            calibrationBox.Add(Text("Run builds with -graphics-calibrate (optional: -graphics-calibrate-delay <s>, -graphics-calibrate-quit), " +
                                    "put the reports in the folder below and load them."));

            var calibrateButton = new Button(() => CalibrationRunner.Run()) { text = "Calibrate here (Play mode)" };
            calibrateButton.SetEnabled(EditorApplication.isPlaying && !CalibrationRunner.IsRunning);
            calibrationBox.Add(Row(calibrateButton, new Button(RevealThisMachinesReports) { text = "Open reports" }));

            var folderField = new TextField("Reports folder") { value = ReportsFolder };
            folderField.RegisterValueChangedCallback(e => ReportsFolder = e.newValue);
            var browse = new Button(() =>
            {
                string folder = EditorUtility.OpenFolderPanel("Calibration reports", ReportsFolder, "");
                if (string.IsNullOrEmpty(folder))
                    return;
                ReportsFolder = folder;
                LoadReports();
                Refresh();
            }) { text = "…" };
            calibrationBox.Add(Row(folderField, browse));
            browse.style.flexGrow = 0;
            calibrationBox.Add(new Button(() => { LoadReports(); Refresh(); }) { text = "Load reports" });

            foreach (string error in loadErrors)
                calibrationBox.Add(Text(error));
            if (machines.Count == 0)
            {
                calibrationBox.Add(Text("No reports."));
                return;
            }

            var settings = Recommender.Settings;
            foreach (var machine in machines.OrderBy(m => m.score))
            {
                var levels = machine.report.levels.Select(l =>
                    $"{l.name} {l.averageFps:0} fps {(l.averageFps >= settings.targetFps ? "✓" : "✗")}");
                calibrationBox.Add(Text($"{machine.score:0.00}  {machine.report.hardware.gpuName}:  {string.Join("   ", levels)}"));
            }

            string[] names = QualitySettings.names;
            var notes = new List<string>();
            var suggested = CutoffSuggester.Suggest(machines, names, settings, notes);
            calibrationBox.Add(Bold("Suggested: " + string.Join(", ", suggested.Select((c, i) => $"{names[i + 1]} from {c:0.00}")) +
                                    $"  (target {settings.targetFps:0} fps)"));
            foreach (string note in notes)
                calibrationBox.Add(Text(note));

            var asset = Resources.Load<ThakaGraphicsSettings>(ThakaGraphicsSettings.ResourceName);
            var use = new Button(() =>
            {
                Undo.RecordObject(asset, "Use suggested cutoffs");
                asset.levelCutoffs = suggested;
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                detected = null;
                Refresh();
            }) { text = "Use suggested cutoffs" };
            use.SetEnabled(asset != null);
            calibrationBox.Add(use);
        }

        void LoadReports()
        {
            machines.Clear();
            loadErrors.Clear();
            var settings = Recommender.Settings;
            var files = new[] { ReportsFolder, CalibrationReport.Folder }
                .Where(Directory.Exists)
                .SelectMany(folder => Directory.GetFiles(folder, "*.json"))
                .Select(Path.GetFullPath)
                .Distinct();

            foreach (string file in files)
            {
                try
                {
                    var report = JsonUtility.FromJson<CalibrationReport>(File.ReadAllText(file));
                    if (report?.hardware == null || report.levels == null)
                        throw new InvalidDataException("not a calibration report");
                    float score = Scoring.Score(report.hardware, report.gpuTestPasses, settings, out _);
                    machines.Add(new CutoffSuggester.Machine { report = report, score = score });
                }
                catch (System.Exception e)
                {
                    loadErrors.Add($"Skipped {Path.GetFileName(file)}: {e.Message}");
                }
            }
        }

        static void RevealThisMachinesReports()
        {
            Directory.CreateDirectory(CalibrationReport.Folder);
            EditorUtility.RevealInFinder(CalibrationReport.Folder);
        }

        void CreateSettings()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsAssetPath));
            AssetDatabase.Refresh();
            AssetDatabase.CreateAsset(CreateInstance<ThakaGraphicsSettings>(), SettingsAssetPath);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<ThakaGraphicsSettings>(SettingsAssetPath));
            Refresh();
        }

        [MenuItem("Tools/Thaka Graphics/Open Guide", priority = 1)]
        static void OpenGuide()
        {
            string guide = Path.GetFullPath(Path.Combine(PackageFolder(), "Documentation", "ThakaGraphics_Guide.html"));
            if (File.Exists(guide))
                Application.OpenURL(new System.Uri(guide).AbsoluteUri);
            else
                Debug.LogWarning($"[Thaka Graphics] Guide not found: {guide}");
        }

        [MenuItem("Tools/Thaka Graphics/Export .unitypackage…", priority = 20)]
        static void Export()
        {
            string path = EditorUtility.SaveFilePanel("Export Thaka Graphics", "", "ThakaGraphics.unitypackage", "unitypackage");
            if (string.IsNullOrEmpty(path))
                return;
            AssetDatabase.ExportPackage(PackageFolder(), path, ExportPackageOptions.Recurse);
            EditorUtility.RevealInFinder(path);
        }

        // The package is the folder above this script's Editor folder, wherever the project put it.
        static string PackageFolder()
        {
            string scriptPath = AssetDatabase.FindAssets($"{nameof(ThakaGraphicsWindow)} t:MonoScript")
                .Select(AssetDatabase.GUIDToAssetPath)
                .First(p => Path.GetFileNameWithoutExtension(p) == nameof(ThakaGraphicsWindow));
            return Path.GetDirectoryName(Path.GetDirectoryName(scriptPath)).Replace('\\', '/');
        }

        static VisualElement Section(VisualElement parent, string title)
        {
            var header = Bold(title);
            header.style.fontSize = 13;
            header.style.marginTop = 10;
            parent.Add(header);
            var box = new VisualElement();
            parent.Add(box);
            return box;
        }

        static Label Text(string text)
        {
            var label = new Label(text);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginBottom = 3;
            return label;
        }

        static Label Bold(string text)
        {
            var label = Text(text);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        static VisualElement Row(params VisualElement[] children)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 3;
            foreach (var child in children)
            {
                child.style.flexGrow = 1;
                row.Add(child);
            }
            return row;
        }
    }
}
