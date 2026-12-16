using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Text by key from the translation sheet. Arabic when the game is in Arabic and the Arabic cell is filled,
    /// otherwise English. An unknown key shows the key itself and warns once. Main thread only.
    /// </summary>
    public static class Loc
    {
        private static StringTable _table;
        private static readonly HashSet<string> Warned = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The sheet in use. Loaded on first use from <see cref="LocalizationKitSettings.Sheet"/>.</summary>
        public static StringTable Table
        {
            get
            {
                if (_table == null) Load(LocalizationKitSettings.Instance.Sheet);
                return _table;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _table = null;
            Warned.Clear();
        }

        public static void Load(TextAsset sheet)
        {
            if (sheet == null)
            {
                WarnOnce("<no sheet>", "[LocalizationKit] No translation sheet set in LocalizationKitSettings: keys show as keys.");
                _table = StringTable.Empty;
                return;
            }
            Load(sheet.text);
        }

        /// <summary>Uses this CSV text as the sheet (tests, or a sheet downloaded at runtime).</summary>
        public static void Load(string csv)
        {
            _table = StringTable.Parse(csv);
            Warned.Clear();
        }

        public static bool Has(string key) => Table.TryGet(key, out _);

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (!Table.TryGet(key, out StringTable.Row row))
            {
                WarnOnce(key, $"[LocalizationKit] Unknown key '{key}': add it to the sheet.");
                return key;
            }
            if (GameLanguage.IsArabic && !string.IsNullOrWhiteSpace(row.Arabic)) return row.Arabic;
            if (!string.IsNullOrWhiteSpace(row.English)) return row.English;
            WarnOnce(key, $"[LocalizationKit] Key '{key}' has no English (sheet row {row.Number}).");
            return key;
        }

        /// <summary><see cref="Get"/> with <c>{0}</c>, <c>{1}</c>… filled in. In Arabic, number values use Arabic digits.</summary>
        public static string Format(string key, params object[] args) => FormatText(Get(key), args);

        /// <summary>Fills <c>{0}</c>… in any text with the same number rules as <see cref="Format"/>.</summary>
        public static string FormatText(string template, params object[] args)
        {
            if (string.IsNullOrEmpty(template) || args == null || args.Length == 0) return template ?? "";
            IFormatProvider provider = GameLanguage.IsArabic ? ArabicNumbers.Provider : CultureInfo.InvariantCulture;
            try
            {
                return string.Format(provider, template, args);
            }
            catch (FormatException)
            {
                WarnOnce(template, $"[LocalizationKit] Bad placeholders in \"{template}\" for {args.Length} value(s).");
                return template;
            }
        }

        private static void WarnOnce(string id, string message)
        {
            if (Warned.Add(id)) Debug.LogWarning(message);
        }
    }
}
