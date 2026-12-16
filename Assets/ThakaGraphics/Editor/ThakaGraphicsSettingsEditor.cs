using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Thaka.Graphics.Editor
{
    // Shows the cutoffs as one labelled score per quality level ("Low from 0.25") instead of a bare list, because the
    // number of values has to match the levels and a list doesn't say which value belongs to which level.
    [CustomEditor(typeof(ThakaGraphicsSettings))]
    class ThakaGraphicsSettingsEditor : UnityEditor.Editor
    {
        VisualElement cutoffsBox;
        Label rangesLabel;
        HelpBox orderWarning;
        int builtSize = -1;

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            var property = serializedObject.GetIterator();
            property.NextVisible(true);
            do
            {
                if (property.name == "m_Script")
                    continue;
                if (property.name == nameof(ThakaGraphicsSettings.levelCutoffs))
                    root.Add(CreateCutoffs(property.Copy()));
                else
                    root.Add(new PropertyField(property.Copy()));
            }
            while (property.NextVisible(false));
            return root;
        }

        VisualElement CreateCutoffs(SerializedProperty cutoffs)
        {
            var container = new VisualElement();
            var header = new Label("Recommendation");
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.marginTop = 13;
            header.style.marginLeft = 3;
            container.Add(header);

            cutoffsBox = new VisualElement();
            container.Add(cutoffsBox);
            BuildCutoffs(cutoffs);
            // Rebuilt only when the number of values changes, so a slider isn't replaced while it's being dragged.
            container.TrackPropertyValue(cutoffs, p =>
            {
                if (p.arraySize != builtSize)
                    BuildCutoffs(p);
                else
                    UpdateSummary(p);
            });
            return container;
        }

        void BuildCutoffs(SerializedProperty cutoffs)
        {
            cutoffsBox.Clear();
            rangesLabel = null;
            orderWarning = null;
            builtSize = cutoffs.arraySize;
            string[] names = QualitySettings.names;
            int needed = names.Length - 1;

            cutoffsBox.Add(Note($"The hardware score (0 to 1) a machine needs for each quality level; below the first it gets {names.FirstOrDefault()}. " +
                                $"{names.Length} levels take {needed} cutoff{(needed == 1 ? "" : "s")}."));
            if (needed <= 0)
                return;

            if (cutoffs.arraySize == 0)
            {
                cutoffsBox.Add(Note("Not set: the score is split evenly. " + Ranges(names, Scoring.EvenCutoffs(names.Length))));
                cutoffsBox.Add(new Button(() => SetCutoffs(cutoffs, Scoring.EvenCutoffs(names.Length))) { text = "Set cutoffs" });
                return;
            }

            if (cutoffs.arraySize != needed)
            {
                cutoffsBox.Add(new HelpBox($"There are {cutoffs.arraySize} cutoffs, but the levels need {needed} " +
                                           $"({string.Join(", ", names.Skip(1))}), so the score is split evenly. " +
                                           "Start again from an even split, or load calibration reports and use the suggested cutoffs.",
                    HelpBoxMessageType.Warning));
                cutoffsBox.Add(new Button(() => SetCutoffs(cutoffs, Scoring.EvenCutoffs(names.Length))) { text = "Reset to an even split" });
                return;
            }

            for (int i = 0; i < needed; i++)
            {
                var slider = new Slider($"{names[i + 1]} from", 0f, 1f) { showInputField = true };
                slider.BindProperty(cutoffs.GetArrayElementAtIndex(i));
                cutoffsBox.Add(slider);
            }
            orderWarning = new HelpBox("Each cutoff has to be at least the one above it, or the levels after it can't be reached.", HelpBoxMessageType.Warning);
            cutoffsBox.Add(orderWarning);
            rangesLabel = Note("");
            cutoffsBox.Add(rangesLabel);
            cutoffsBox.Add(new Button(() => SetCutoffs(cutoffs, new List<float>()))
                { text = "Clear (even split)", tooltip = "An empty list splits the score evenly." });
            UpdateSummary(cutoffs);
        }

        void UpdateSummary(SerializedProperty cutoffs)
        {
            if (rangesLabel == null)
                return;
            var values = Enumerable.Range(0, cutoffs.arraySize).Select(i => cutoffs.GetArrayElementAtIndex(i).floatValue).ToList();
            rangesLabel.text = Ranges(QualitySettings.names, values);
            bool ascending = values.Zip(values.Skip(1), (a, b) => a <= b).All(ok => ok);
            orderWarning.style.display = ascending ? DisplayStyle.None : DisplayStyle.Flex;
        }

        static string Ranges(string[] names, IList<float> cutoffs)
        {
            var parts = new List<string> { $"{names[0]} below {cutoffs[0]:0.00}" };
            for (int i = 1; i < cutoffs.Count; i++)
                parts.Add($"{names[i]} {cutoffs[i - 1]:0.00}–{cutoffs[i]:0.00}");
            parts.Add($"{names[cutoffs.Count]} from {cutoffs[cutoffs.Count - 1]:0.00}");
            return string.Join("  ·  ", parts) + ".";
        }

        void SetCutoffs(SerializedProperty cutoffs, List<float> values)
        {
            serializedObject.Update();
            cutoffs.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                cutoffs.GetArrayElementAtIndex(i).floatValue = values[i];
            serializedObject.ApplyModifiedProperties();
            BuildCutoffs(cutoffs);
        }

        static Label Note(string text)
        {
            var label = new Label(text);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginLeft = 3;
            label.style.marginBottom = 4;
            return label;
        }
    }
}
