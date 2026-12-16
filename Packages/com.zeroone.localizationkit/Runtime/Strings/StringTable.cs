using System;
using System.Collections.Generic;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// The translation sheet, parsed: <c>textID,English,Arabic,Status,Context,Notes</c>.
    /// Columns are found by their header names (any order, any case); without a header the order above is assumed.
    /// Spreadsheet error cells (<c>#NAME?</c> and the like, written by Excel for a cell starting with + or =) are read
    /// as empty and flagged, so they never reach the screen.
    /// </summary>
    public sealed class StringTable
    {
        public sealed class Row
        {
            /// <summary>The spreadsheet row number (header = 1), for messages the translator can find.</summary>
            public int Number;
            public string Key = "";
            public string English = "";
            public string Arabic = "";
            public string Context = "";
            public bool EnglishWasErrorCell;
            public bool ArabicWasErrorCell;
        }

        private static readonly HashSet<string> ErrorCells = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "#NAME?", "#VALUE!", "#REF!", "#N/A", "#DIV/0!", "#NUM!", "#NULL!", "#SPILL!", "#CALC!", "#GETTING_DATA",
        };

        private readonly Dictionary<string, Row> _byKey = new Dictionary<string, Row>(StringComparer.Ordinal);
        private readonly List<Row> _rows = new List<Row>();

        public static StringTable Empty => new StringTable();

        /// <summary>Every data row in sheet order, duplicates included (the first one wins in lookups).</summary>
        public IReadOnlyList<Row> Rows => _rows;

        /// <summary>True when the sheet had a header row naming its columns.</summary>
        public bool HasHeader { get; private set; }

        public int Count => _byKey.Count;

        public bool TryGet(string key, out Row row) => _byKey.TryGetValue(key ?? "", out row);

        public static bool IsErrorCell(string cell) => cell != null && ErrorCells.Contains(cell.Trim());

        public static StringTable Parse(string csv)
        {
            var table = new StringTable();
            List<string[]> rows = CsvReader.Parse(csv);
            if (rows.Count == 0) return table;

            int key = 0, english = 1, arabic = 2, context = 4;
            int first = 0;
            if (TryReadHeader(rows[0], ref key, ref english, ref arabic, ref context))
            {
                table.HasHeader = true;
                first = 1;
            }

            for (int i = first; i < rows.Count; i++)
            {
                string[] cells = rows[i];
                string id = Cell(cells, key).Trim();
                if (id.Length == 0) continue;

                var row = new Row { Number = i + 1, Key = id, Context = Cell(cells, context) };
                row.English = Clean(Cell(cells, english), out row.EnglishWasErrorCell);
                row.Arabic = Clean(Cell(cells, arabic), out row.ArabicWasErrorCell);
                table._rows.Add(row);
                if (!table._byKey.ContainsKey(id)) table._byKey.Add(id, row);
            }
            return table;
        }

        private static bool TryReadHeader(string[] header, ref int key, ref int english, ref int arabic, ref int context)
        {
            int k = -1, en = -1, ar = -1, cx = -1;
            for (int i = 0; i < header.Length; i++)
            {
                switch (header[i].Trim().ToLowerInvariant())
                {
                    case "textid": case "key": case "id": k = i; break;
                    case "english": case "en": en = i; break;
                    case "arabic": case "ar": ar = i; break;
                    case "context": cx = i; break;
                }
            }
            if (k < 0 && en < 0) return false;
            if (k >= 0) key = k;
            if (en >= 0) english = en;
            if (ar >= 0) arabic = ar;
            context = cx;
            return true;
        }

        private static string Cell(string[] cells, int index) => index >= 0 && index < cells.Length ? cells[index] : "";

        private static string Clean(string cell, out bool wasError)
        {
            wasError = IsErrorCell(cell);
            return wasError ? "" : cell;
        }
    }
}
