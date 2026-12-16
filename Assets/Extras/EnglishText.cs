using System.Collections.Generic;
using System.Text.RegularExpressions;
using ZeroOne.LocalizationKit;

namespace LocalizationExtras
{
    // Text that reaches the screen in English from code that knows nothing of the sheet (status lines, a server's
    // messages, a package's labels). Shown in the player's language when a sheet row with the given key prefix has the same English,
    // including templates like "Connecting to {0}…". Only rows with that prefix, so a template such as "{0} or {1}"
    // can't catch unrelated text.
    public static class EnglishText
    {
        class Rows
        {
            public readonly Dictionary<string, string> keys = new();
            public readonly List<(Regex pattern, string key)> templates = new();
        }

        static StringTable table;
        static readonly Dictionary<string, Rows> byPrefix = new();

        public static string Translate(string english, string keyPrefix)
        {
            if (string.IsNullOrEmpty(english) || !GameLanguage.IsArabic) return english ?? "";
            Rows rows = RowsFor(keyPrefix);
            if (rows.keys.TryGetValue(english, out string key)) return Loc.Get(key);
            foreach (var (pattern, templateKey) in rows.templates)
            {
                var match = pattern.Match(english);
                if (!match.Success) continue;
                var values = new object[match.Groups.Count - 1];
                for (int i = 0; i < values.Length; i++) values[i] = Value(match.Groups[$"p{i}"].Value, keyPrefix);
                return Loc.Format(templateKey, values);
            }
            return english;
        }

        // A whole number becomes a number, so it shows in Arabic digits; other values ("Medium" in "Auto (Medium)")
        // are translated too when the sheet has them.
        static object Value(string text, string keyPrefix) =>
            int.TryParse(text, out int number) ? number : Translate(text, keyPrefix);

        static Rows RowsFor(string keyPrefix)
        {
            if (table != Loc.Table)
            {
                table = Loc.Table;
                byPrefix.Clear();
            }
            if (byPrefix.TryGetValue(keyPrefix, out Rows rows)) return rows;
            byPrefix[keyPrefix] = rows = new Rows();
            foreach (StringTable.Row row in table.Rows)
            {
                if (!row.Key.StartsWith(keyPrefix)) continue;
                if (!row.English.Contains("{")) rows.keys.TryAdd(row.English, row.Key);
                else rows.templates.Add((new Regex("^" + Regex.Replace(Regex.Escape(row.English), @"\\\{(\d+)}", "(?<p$1>.+?)") + "$"), row.Key));
            }
            return rows;
        }
    }
}
