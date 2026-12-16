using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ZeroOne.LocalizationKit.Editor
{
    /// <summary>
    /// Tools → Localization Kit → Check Sheet. Errors block shipping; the missing-Arabic list goes to the translator.
    /// </summary>
    internal static class SheetCheck
    {
        internal sealed class Report
        {
            public readonly List<string> Errors = new List<string>();
            public readonly List<string> MissingArabic = new List<string>();
            public int Keys;
        }

        private static readonly Regex KeyPattern = new Regex("^[a-z0-9]+(_[a-z0-9]+)*$");
        private static readonly Regex Placeholder = new Regex(@"\{(\d+)(?:[,:][^}]*)?\}");

        [MenuItem(KitPaths.Menu + "Check Sheet", priority = 40)]
        private static void CheckFromMenu()
        {
            LocalizationKitSettings settings = KitPaths.LoadSettings();
            if (settings == null || settings.Sheet == null)
            {
                EditorUtility.DisplayDialog("Check Sheet", "No sheet. Run Tools → Localization Kit → Set Up Project first.", "OK");
                return;
            }

            Report report = Check(settings.Sheet.text);
            string path = AssetDatabase.GetAssetPath(settings.Sheet);
            foreach (string error in report.Errors) Debug.LogError($"[LocalizationKit] {path}: {error}", settings.Sheet);
            if (report.MissingArabic.Count > 0)
                Debug.LogWarning($"[LocalizationKit] {report.MissingArabic.Count} key(s) without Arabic (send to the translator):\n" +
                                 string.Join("\n", report.MissingArabic), settings.Sheet);

            string summary = $"{report.Keys} keys\n{report.Errors.Count} error(s)\n{report.MissingArabic.Count} without Arabic";
            Debug.Log($"[LocalizationKit] Check Sheet: {summary.Replace("\n", ", ")}");
            EditorUtility.DisplayDialog("Check Sheet", summary + (report.Errors.Count > 0 ? "\n\nDetails in the Console." : ""), "OK");
        }

        internal static Report Check(string csv)
        {
            var report = new Report();
            StringTable table = StringTable.Parse(csv);
            report.Keys = table.Count;
            if (!table.HasHeader) report.Errors.Add("No header row (textID,English,Arabic,Status,Context,Notes).");

            var seen = new Dictionary<string, int>();
            foreach (StringTable.Row row in table.Rows)
            {
                string at = $"row {row.Number} '{row.Key}'";
                if (seen.TryGetValue(row.Key, out int firstRow)) report.Errors.Add($"{at}: duplicate key (first on row {firstRow}).");
                else seen.Add(row.Key, row.Number);

                if (!KeyPattern.IsMatch(row.Key)) report.Errors.Add($"{at}: key must be lower_snake_case.");
                if (row.EnglishWasErrorCell) report.Errors.Add($"{at}: English is a spreadsheet error cell (#NAME? …). Type ' before + or =.");
                if (row.ArabicWasErrorCell) report.Errors.Add($"{at}: Arabic is a spreadsheet error cell (#NAME? …). Type ' before + or =.");
                if (string.IsNullOrWhiteSpace(row.English) && !row.EnglishWasErrorCell) report.Errors.Add($"{at}: empty English.");

                if (string.IsNullOrWhiteSpace(row.Arabic))
                {
                    if (!row.ArabicWasErrorCell) report.MissingArabic.Add(row.Key);
                }
                else if (!SamePlaceholders(row.English, row.Arabic))
                {
                    report.Errors.Add($"{at}: {{0}} placeholders differ between English and Arabic.");
                }
            }
            return report;
        }

        private static bool SamePlaceholders(string english, string arabic) =>
            Placeholders(english).SetEquals(Placeholders(arabic));

        private static HashSet<string> Placeholders(string text) =>
            new HashSet<string>(Placeholder.Matches(text ?? "").Cast<Match>().Select(m => m.Groups[1].Value));
    }
}
