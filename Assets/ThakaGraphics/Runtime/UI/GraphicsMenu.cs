using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Thaka.Graphics
{
    // Links a graphics menu's own dropdowns and buttons to GraphicsOptions: each dropdown is filled from its labels and
    // writes its index back. Every field is optional, and without an Apply button each change applies at once.
    // Add it to any menu (Tools > Thaka Graphics > Menu UI does it and finds the controls by name).
    [AddComponentMenu("Thaka Graphics/Graphics Menu")]
    public class GraphicsMenu : MonoBehaviour
    {
        [Header("Dropdowns (TextMeshPro or uGUI)")]
        public Selectable preset;
        public Selectable resolution;
        public Selectable displayMode;
        public Selectable fpsLimit;

        [Header("Buttons")]
        [Tooltip("Empty = every change applies at once.")]
        public Button apply;
        public Button cancel;
        public Button resetToDefaults;

        [Header("Optional")]
        [Tooltip("TextMeshPro or uGUI text showing the running preset and unapplied changes.")]
        public Graphic status;
        [Tooltip("Hidden where the game can't choose its resolution (mobile, WebGL, consoles). Empty = the resolution and display mode dropdowns themselves.")]
        public GameObject[] resolutionRows = Array.Empty<GameObject>();

        bool AppliesAtOnce => apply == null;

        public static bool IsDropdown(Selectable selectable) => selectable is TMP_Dropdown || selectable is Dropdown;

        void Awake()
        {
            EnsureEventSystem();
            Listen(preset, i => GraphicsOptions.PresetIndex = i);
            Listen(resolution, i => GraphicsOptions.ResolutionIndex = i);
            Listen(displayMode, i => GraphicsOptions.FullScreenModeIndex = i);
            Listen(fpsLimit, i => GraphicsOptions.FpsLimitIndex = i);
            if (apply != null)
                apply.onClick.AddListener(GraphicsOptions.Apply);
            if (cancel != null)
                cancel.onClick.AddListener(GraphicsOptions.DiscardChanges);
            if (resetToDefaults != null)
                resetToDefaults.onClick.AddListener(ResetToDefaults);

            bool supported = GraphicsOptions.IsResolutionSupported;
            if (resolutionRows.Length > 0)
            {
                foreach (var row in resolutionRows)
                {
                    if (row != null)
                        row.SetActive(supported);
                }
            }
            else
            {
                foreach (var dropdown in new[] { resolution, displayMode })
                {
                    if (dropdown != null)
                        dropdown.gameObject.SetActive(supported);
                }
            }
        }

        // Opening the menu starts from what's applied; leaving it without Apply drops the edits.
        void OnEnable()
        {
            GraphicsOptions.DiscardChanges();
            GraphicsOptions.Changed += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            GraphicsOptions.Changed -= Refresh;
            GraphicsOptions.DiscardChanges();
        }

        void OnValidate()
        {
            WarnIfNotDropdown(preset, nameof(preset));
            WarnIfNotDropdown(resolution, nameof(resolution));
            WarnIfNotDropdown(displayMode, nameof(displayMode));
            WarnIfNotDropdown(fpsLimit, nameof(fpsLimit));
            if (status != null && status is not TMP_Text && status is not Text)
                Debug.LogWarning($"[Thaka Graphics] {name}: status needs a Text or TextMeshPro text, not a {status.GetType().Name}.", this);
        }

        void WarnIfNotDropdown(Selectable selectable, string field)
        {
            if (selectable != null && !IsDropdown(selectable))
                Debug.LogWarning($"[Thaka Graphics] {name}: {field} needs a Dropdown or TMP_Dropdown, not a {selectable.GetType().Name}.", this);
        }

        void Listen(Selectable dropdown, Action<int> setIndex)
        {
            Action<int> onChanged = i =>
            {
                setIndex(i);
                if (AppliesAtOnce)
                    GraphicsOptions.Apply();
            };
            if (dropdown is TMP_Dropdown tmp)
                tmp.onValueChanged.AddListener(i => onChanged(i));
            else if (dropdown is Dropdown legacy)
                legacy.onValueChanged.AddListener(i => onChanged(i));
        }

        void ResetToDefaults()
        {
            GraphicsOptions.ResetToDefaults();
            if (AppliesAtOnce)
                GraphicsOptions.Apply();
        }

        void Refresh()
        {
            Fill(preset, GraphicsOptions.PresetLabels, GraphicsOptions.PresetIndex);
            Fill(resolution, GraphicsOptions.ResolutionLabels, GraphicsOptions.ResolutionIndex);
            Fill(displayMode, GraphicsOptions.FullScreenModeLabels, GraphicsOptions.FullScreenModeIndex);
            Fill(fpsLimit, GraphicsOptions.FpsLimitLabels, GraphicsOptions.FpsLimitIndex);

            bool changed = GraphicsOptions.HasUnappliedChanges;
            if (apply != null)
                apply.interactable = changed;
            if (cancel != null)
                cancel.interactable = changed;
            SetText(status, $"Running: {GraphicsPresets.NameOf(GraphicsOptions.ActivePreset)}" + (changed ? "   ·   unapplied changes" : ""));
        }

        // Options are only rebuilt when their text changed, so an open dropdown isn't disturbed.
        static void Fill(Selectable dropdown, List<string> labels, int index)
        {
            if (dropdown is TMP_Dropdown tmp)
            {
                if (!SameLabels(tmp.options.ConvertAll(o => o.text), labels))
                {
                    tmp.ClearOptions();
                    tmp.AddOptions(labels);
                }
                tmp.SetValueWithoutNotify(Mathf.Max(0, index));
                tmp.RefreshShownValue();
            }
            else if (dropdown is Dropdown legacy)
            {
                if (!SameLabels(legacy.options.ConvertAll(o => o.text), labels))
                {
                    legacy.ClearOptions();
                    legacy.AddOptions(labels);
                }
                legacy.SetValueWithoutNotify(Mathf.Max(0, index));
                legacy.RefreshShownValue();
            }
        }

        static bool SameLabels(List<string> current, List<string> labels)
        {
            if (current.Count != labels.Count)
                return false;
            for (int i = 0; i < labels.Count; i++)
            {
                if (current[i] != labels[i])
                    return false;
            }
            return true;
        }

        static void SetText(Graphic graphic, string text)
        {
            if (graphic is TMP_Text tmp)
                tmp.text = text;
            else if (graphic is Text legacy)
                legacy.text = text;
        }

        // The menu works in any scene: it adds an EventSystem with the input module the project uses when there's none.
        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
                return;
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            var inputSystemModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            eventSystem.AddComponent(inputSystemModule ?? typeof(StandaloneInputModule));
        }
    }
}
