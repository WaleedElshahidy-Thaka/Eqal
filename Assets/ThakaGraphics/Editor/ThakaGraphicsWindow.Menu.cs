#if THAKA_GRAPHICS_UGUI
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;

namespace Thaka.Graphics.Editor
{
    // Links a project's own menu: adds a GraphicsMenu to the menu's root, finds its dropdowns and buttons by name,
    // and shows the component so anything missed can be dragged in.
    public partial class ThakaGraphicsWindow
    {
        [SerializeField] GameObject menuRoot;
        VisualElement menuBox;
        VisualElement menuSummary;

        partial void AddMenuSection(VisualElement parent)
        {
            var box = Section(parent, "Menu UI");
            box.Add(Text("Link your own dropdowns and buttons instead of using the sample prefab. Pick your menu's root object: " +
                         "a Graphics Menu component is added there and finds its controls by name; drag in any it missed. " +
                         "TextMeshPro and uGUI controls both work, and every field is optional."));

            var rootField = new ObjectField("Menu root") { objectType = typeof(GameObject), allowSceneObjects = true, value = menuRoot };
            rootField.RegisterValueChangedCallback(e =>
            {
                menuRoot = e.newValue as GameObject;
                RefreshMenu();
            });
            var useSelection = new Button(() =>
            {
                if (Selection.activeGameObject != null)
                    rootField.value = Selection.activeGameObject;
            }) { text = "Use selection" };
            box.Add(Row(rootField, useSelection));
            useSelection.style.flexGrow = 0;

            menuBox = new VisualElement();
            box.Add(menuBox);
        }

        partial void RefreshMenu()
        {
            if (menuBox == null)
                return;
            menuBox.Clear();
            if (menuRoot == null)
            {
                menuBox.Add(Text("Select your menu in the Hierarchy and press Use selection."));
                return;
            }

            var menu = menuRoot.GetComponent<GraphicsMenu>();
            if (menu == null)
            {
                menuBox.Add(new Button(() =>
                {
                    var added = Undo.AddComponent<GraphicsMenu>(menuRoot);
                    FindControls(added);
                    RefreshMenu();
                }) { text = "Add Graphics Menu and find controls" });
                return;
            }

            menuBox.Add(new Button(() => { FindControls(menu); RefreshMenu(); })
                { text = "Find controls by name", tooltip = "Fills only the empty fields." });
            var inspector = new InspectorElement(menu);
            inspector.TrackSerializedObjectValue(new SerializedObject(menu), _ => RefreshMenuSummary(menu));
            menuBox.Add(inspector);
            menuSummary = new VisualElement();
            menuBox.Add(menuSummary);
            RefreshMenuSummary(menu);
        }

        void RefreshMenuSummary(GraphicsMenu menu)
        {
            if (menuSummary == null || menu == null)
                return;
            menuSummary.Clear();
            var missing = new List<string>();
            if (menu.preset == null) missing.Add("preset");
            if (menu.resolution == null) missing.Add("resolution");
            if (menu.displayMode == null) missing.Add("display mode");
            if (menu.fpsLimit == null) missing.Add("FPS limit");
            if (menu.cancel == null) missing.Add("cancel");
            if (menu.resetToDefaults == null) missing.Add("reset");
            menuSummary.Add(Bold(missing.Count == 0 ? "Everything is linked." : "Not linked: " + string.Join(", ", missing) + "."));
            if (menu.apply == null)
                menuSummary.Add(Text("No Apply button: every change applies as soon as it's picked."));
            foreach (string conflict in Conflicts(menu))
                menuSummary.Add(new HelpBox(conflict, HelpBoxMessageType.Warning));
        }

        // A control that another script still drives would fight the Graphics Menu: an old quality dropdown, for
        // example, refills the options with the level names and sets the level itself from the new indexes.
        static IEnumerable<string> Conflicts(GraphicsMenu menu)
        {
            var controls = new Selectable[] { menu.preset, menu.resolution, menu.displayMode, menu.fpsLimit, menu.apply, menu.cancel, menu.resetToDefaults };
            foreach (var control in controls.Where(c => c != null).Distinct())
            {
                var scripts = control.GetComponents<MonoBehaviour>()
                    .Where(m => m != null && m != control && m != menu && !IsUnityUi(m))
                    .Select(m => m.GetType().Name)
                    .ToList();
                int listeners = control switch
                {
                    TMP_Dropdown tmp => tmp.onValueChanged.GetPersistentEventCount(),
                    Dropdown legacy => legacy.onValueChanged.GetPersistentEventCount(),
                    UnityEngine.UI.Button button => button.onClick.GetPersistentEventCount(),
                    _ => 0,
                };
                if (listeners > 0)
                    scripts.Add($"{listeners} event listener{(listeners > 1 ? "s" : "")} set in the Inspector");
                if (scripts.Count > 0)
                    yield return $"{control.name} is also driven by {string.Join(", ", scripts)}. Remove it, or the two will fight over this control.";
            }
        }

        static bool IsUnityUi(MonoBehaviour behaviour)
        {
            string ns = behaviour.GetType().Namespace ?? "";
            return ns.StartsWith("UnityEngine") || ns.StartsWith("TMPro");
        }

        static void FindControls(GraphicsMenu menu)
        {
            Undo.RecordObject(menu, "Find graphics menu controls");
            var dropdowns = menu.GetComponentsInChildren<Selectable>(true).Where(GraphicsMenu.IsDropdown).Where(s => !IsLinked(menu, s)).ToList();
            var buttons = menu.GetComponentsInChildren<UnityEngine.UI.Button>(true).Where(b => !IsLinked(menu, b)).ToList();

            // Resolution goes before display mode, so a "Screen resolution" row isn't taken for the screen mode.
            if (menu.preset == null) menu.preset = Pick(dropdowns, "preset", "quality", "graphics");
            if (menu.resolution == null) menu.resolution = Pick(dropdowns, "resolution");
            if (menu.displayMode == null) menu.displayMode = Pick(dropdowns, "display", "fullscreen", "full screen", "mode", "window");
            if (menu.fpsLimit == null) menu.fpsLimit = Pick(dropdowns, "fps", "frame");
            if (menu.apply == null) menu.apply = Pick(buttons, "apply", "save", "confirm", "ok");
            if (menu.cancel == null) menu.cancel = Pick(buttons, "cancel", "discard", "revert", "undo");
            if (menu.resetToDefaults == null) menu.resetToDefaults = Pick(buttons, "reset", "default");
            if (menu.status == null)
            {
                menu.status = Pick(TextsUnder(menu.transform).ToList(), "status");
            }

            EditorUtility.SetDirty(menu);
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
            if (!EditorApplication.isPlaying)
                EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        }

        static bool IsLinked(GraphicsMenu menu, Object control) =>
            control == menu.preset || control == menu.resolution || control == menu.displayMode || control == menu.fpsLimit ||
            control == menu.apply || control == menu.cancel || control == menu.resetToDefaults;

        // A control's own name is the surest sign, then its own text (a button's caption), then its row: the parent's name,
        // or the labels next to it when it's the only control in that row.
        static T Pick<T>(List<T> candidates, params string[] words) where T : Component
        {
            var clues = new System.Func<T, string>[] { c => c.name, OwnText, c => c.transform.parent ? c.transform.parent.name : "", RowLabels };
            foreach (var clue in clues)
            {
                foreach (var candidate in candidates)
                {
                    string text = clue(candidate).ToLowerInvariant();
                    if (words.Any(text.Contains))
                    {
                        candidates.Remove(candidate);
                        return candidate;
                    }
                }
            }
            return null;
        }

        // Only a button's caption: a dropdown's text is its current option, which says nothing about what it sets.
        static string OwnText(Component control) =>
            control is UnityEngine.UI.Button ? string.Join(" ", TextsUnder(control.transform).Select(TextOf)) : "";

        static string RowLabels(Component control)
        {
            var row = control.transform.parent;
            if (row == null || row.GetComponentsInChildren<Selectable>(true).Any(s => !s.transform.IsChildOf(control.transform)))
                return "";
            return string.Join(" ", TextsUnder(row).Where(t => !t.transform.IsChildOf(control.transform)).Select(TextOf));
        }

        static IEnumerable<Graphic> TextsUnder(Transform root) => root.GetComponentsInChildren<Graphic>(true).Where(g => g is TMP_Text || g is Text);

        static string TextOf(Graphic graphic) => graphic is TMP_Text tmp ? tmp.text : graphic is Text text ? text.text : "";
    }
}
#endif
