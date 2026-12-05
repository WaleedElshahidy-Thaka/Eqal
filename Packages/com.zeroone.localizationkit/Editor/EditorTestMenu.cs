using UnityEditor;
using UnityEngine;

namespace ZeroOne.LocalizationKit.Editor
{
    /// <summary>
    /// Tools → Localization Kit → Test In Arabic: Play mode has no launcher to pass <c>--lang=ar</c>.
    /// Per machine (EditorPrefs), never in a build. Switching during Play changes the language at once.
    /// </summary>
    internal static class EditorTestMenu
    {
        private const string Item = KitPaths.Menu + "Test In Arabic (Editor)";

        [MenuItem(Item, priority = 20)]
        private static void Toggle()
        {
            bool arabic = !GameLanguage.EditorTestArabic;
            GameLanguage.EditorTestArabic = arabic;
            if (Application.isPlaying) GameLanguage.Set(arabic);
            Debug.Log($"[LocalizationKit] Editor test language: {(arabic ? "Arabic" : "English")}.");
        }

        [MenuItem(Item, isValidateFunction: true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(Item, GameLanguage.EditorTestArabic);
            return true;
        }
    }
}
