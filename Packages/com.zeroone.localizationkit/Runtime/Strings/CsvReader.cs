using System.Collections.Generic;
using System.Text;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// RFC 4180 reader: commas, quoted cells, <c>""</c> inside quotes, line breaks inside quotes, a UTF-8 BOM.
    /// Excel's "CSV UTF-8" export is exactly this format. A line break inside a cell becomes <c>\n</c>, as TMP expects.
    /// </summary>
    public static class CsvReader
    {
        public static List<string[]> Parse(string text)
        {
            var rows = new List<string[]>();
            if (string.IsNullOrEmpty(text)) return rows;

            var row = new List<string>();
            var cell = new StringBuilder();
            bool inQuotes = false;
            int start = text[0] == '﻿' ? 1 : 0;

            for (int i = start; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') inQuotes = false;
                    else if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') { }
                    else cell.Append(c);
                    continue;
                }

                switch (c)
                {
                    case '"': inQuotes = true; break;
                    case ',': row.Add(cell.ToString()); cell.Clear(); break;
                    case '\r': break;
                    case '\n': EndRow(); break;
                    default: cell.Append(c); break;
                }
            }
            if (cell.Length > 0 || row.Count > 0) EndRow();
            return rows;

            void EndRow()
            {
                row.Add(cell.ToString());
                cell.Clear();
                if (!(row.Count == 1 && row[0].Length == 0)) rows.Add(row.ToArray());
                row.Clear();
            }
        }
    }
}
