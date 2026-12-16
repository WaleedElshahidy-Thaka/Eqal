using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ZeroOne.LocalizationKit;

namespace LocalizationExtras
{
    // The translator sheet downloaded from the CDN (RemoteStringsUpdater), laid over the sheet built into the game,
    // so a text fix reaches players without a new build. Each cell is checked against this build first: a key the
    // build doesn't have is skipped (it belongs to a newer version), and so is a cell whose {0} placeholders differ
    // from the built-in English (the code fills those in). A skipped cell keeps the built-in text.
    // The kit can only swap its whole sheet (Loc.Load), so the result is a merged sheet, and labels are redrawn here.
    public static class RemoteStrings
    {
        public sealed class Result
        {
            public string MergedCsv;
            public int Used;
            public readonly List<string> Skipped = new();
            public bool IsSheet => MergedCsv != null;
        }

        public static event Action Applied;

        public static Result Apply(string builtInCsv, string remoteCsv)
        {
            Result result = Merge(builtInCsv, remoteCsv);
            if (!result.IsSheet) return result;
            Loc.Load(result.MergedCsv);
            foreach (var label in UnityEngine.Object.FindObjectsByType<LocalizedLabel>(UnityEngine.FindObjectsSortMode.None))
                label.Refresh();
            Applied?.Invoke();
            return result;
        }

        // Null MergedCsv when the download isn't a sheet at all (an error page, an empty file).
        public static Result Merge(string builtInCsv, string remoteCsv)
        {
            var result = new Result();
            StringTable remote = StringTable.Parse(remoteCsv ?? "");
            if (!remote.HasHeader || remote.Count == 0) return result;

            StringTable builtIn = StringTable.Parse(builtInCsv ?? "");
            var rows = new Dictionary<string, (string English, string Arabic, string Context)>();
            var order = new List<string>();
            foreach (StringTable.Row row in builtIn.Rows)
            {
                if (rows.ContainsKey(row.Key)) continue;
                rows[row.Key] = (row.English, row.Arabic, row.Context);
                order.Add(row.Key);
            }

            foreach (StringTable.Row row in remote.Rows)
            {
                if (!rows.TryGetValue(row.Key, out var own))
                {
                    result.Skipped.Add($"{row.Key}: not in this version of the game");
                    continue;
                }
                string english = Cell(row.English, row.Key, "English", own.English, result);
                string arabic = Cell(row.Arabic, row.Key, "Arabic", own.English, result);
                if (english == null && arabic == null) continue;
                rows[row.Key] = (english ?? own.English, arabic ?? own.Arabic, own.Context);
                result.Used++;
            }

            var csv = new StringBuilder("textID,English,Arabic,Context\n");
            foreach (string key in order)
            {
                var (english, arabic, context) = rows[key];
                csv.Append(Quote(key)).Append(',').Append(Quote(english)).Append(',')
                   .Append(Quote(arabic)).Append(',').Append(Quote(context)).Append('\n');
            }
            result.MergedCsv = csv.ToString();
            return result;
        }

        // Null when empty, or when its placeholders don't match the built-in English.
        static string Cell(string text, string key, string column, string ownEnglish, Result result)
        {
            if (string.IsNullOrEmpty(text)) return null;
            if (Placeholders(text) == Placeholders(ownEnglish)) return text;
            result.Skipped.Add($"{key} ({column}): placeholders {{{Placeholders(text)}}} differ from the game's {{{Placeholders(ownEnglish)}}}");
            return null;
        }

        static readonly Regex Placeholder = new(@"\{(\d+)(?:[,:][^}]*)?\}");

        // The placeholder numbers a text uses, sorted: "{1} of {0}" → "0,1".
        public static string Placeholders(string text) =>
            string.Join(",", Placeholder.Matches(text ?? "").Cast<System.Text.RegularExpressions.Match>().Select(m => int.Parse(m.Groups[1].Value)).Distinct().OrderBy(n => n));

        static string Quote(string cell)
        {
            cell ??= "";
            return cell.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? cell : "\"" + cell.Replace("\"", "\"\"") + "\"";
        }
    }
}
