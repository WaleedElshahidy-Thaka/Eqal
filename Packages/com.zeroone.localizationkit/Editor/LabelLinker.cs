using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ZeroOne.LocalizationKit.Editor
{
    /// <summary>
    /// Tools → Localization Kit → Link Labels In Selection. For every TMP label under the selected objects (scene or
    /// open prefab) whose text matches exactly one English cell in the sheet, adds a <see cref="LocalizedLabel"/> with
    /// that key. Undoable. Labels with no match, or several, are listed for you to handle by hand.
    /// </summary>
    internal static class LabelLinker
    {
        [MenuItem(KitPaths.Menu + "Link Labels In Selection", priority = 41)]
        private static void LinkSelection()
        {
            LocalizationKitSettings settings = KitPaths.LoadSettings();
            if (settings == null || settings.Sheet == null)
            {
                EditorUtility.DisplayDialog("Link Labels", "No sheet. Run Tools → Localization Kit → Set Up Project first.", "OK");
                return;
            }

            Dictionary<string, List<string>> keysByEnglish = KeysByEnglish(StringTable.Parse(settings.Sheet.text));
            var linked = new List<string>();
            var unmatched = new List<string>();
            var ambiguous = new List<string>();

            foreach (GameObject root in Selection.gameObjects)
            foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.GetComponent<LocalizedLabel>() != null) continue;
                string text = Normalize(label.text);
                if (text.Length == 0 || !HasLetter(text)) continue;
                string where = PathOf(label.transform);

                if (!keysByEnglish.TryGetValue(text, out List<string> keys)) { unmatched.Add($"{where}: \"{text}\""); continue; }
                if (keys.Count > 1) { ambiguous.Add($"{where}: \"{text}\" → {string.Join(", ", keys)}"); continue; }

                var localized = Undo.AddComponent<LocalizedLabel>(label.gameObject);
                var serialized = new SerializedObject(localized);
                serialized.FindProperty("key").stringValue = keys[0];
                serialized.ApplyModifiedProperties();
                linked.Add($"{where} → {keys[0]}");
            }

            if (linked.Count > 0) Debug.Log($"[LocalizationKit] Linked {linked.Count} label(s):\n" + string.Join("\n", linked));
            if (ambiguous.Count > 0) Debug.LogWarning($"[LocalizationKit] {ambiguous.Count} label(s) match several keys, pick one by hand:\n" + string.Join("\n", ambiguous));
            if (unmatched.Count > 0) Debug.LogWarning($"[LocalizationKit] {unmatched.Count} label(s) with no key in the sheet (add keys, then run again):\n" + string.Join("\n", unmatched));
            EditorUtility.DisplayDialog("Link Labels",
                $"{linked.Count} linked\n{ambiguous.Count} match several keys\n{unmatched.Count} with no key\n\nDetails in the Console.", "OK");
        }

        [MenuItem(KitPaths.Menu + "Link Labels In Selection", isValidateFunction: true)]
        private static bool LinkSelectionValidate() => Selection.gameObjects.Length > 0;

        private static Dictionary<string, List<string>> KeysByEnglish(StringTable table)
        {
            var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (StringTable.Row row in table.Rows)
            {
                string english = Normalize(row.English);
                if (english.Length == 0) continue;
                if (!map.TryGetValue(english, out List<string> keys)) map[english] = keys = new List<string>();
                if (!keys.Contains(row.Key)) keys.Add(row.Key);
            }
            return map;
        }

        private static string Normalize(string text) => string.Join(" ", (text ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

        private static bool HasLetter(string text) => text.Any(char.IsLetter);

        private static string PathOf(Transform t)
        {
            var names = new Stack<string>();
            for (; t != null; t = t.parent) names.Push(t.name);
            return string.Join("/", names);
        }
    }
}
