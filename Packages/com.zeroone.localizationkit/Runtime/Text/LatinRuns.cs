using System.Collections.Generic;
using System.Text;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Keeps Latin text inside Arabic in its written order, rich-text tags included.
    /// RTLTMPro holds a Latin run together only through letters, digits and spaces: punctuation next to a space
    /// or any tag splits it, and the parts come out reversed ("a, b" showed as "b a,", "port: int" as "int port:",
    /// colored code "from hub import" as "import hub from"). Standard bidi keeps such a run whole.
    /// So each Latin run is taken out before RTLTMPro (one placeholder character, which RTLTMPro keeps as a unit)
    /// and put back afterwards already laid out for TMP's right-to-left mode.
    /// </summary>
    /// <remarks>
    /// A Latin run goes from the first Latin letter or Western digit to the last one before Arabic or the line end,
    /// with the tags right around it. A line with no Arabic at all (a code line) is one run.
    /// TMP's right-to-left mode draws stored characters from the right, so a run is stored reversed; its tags are
    /// re-paired so they still wrap the same characters (a closing tag now comes first and becomes the opener).
    /// </remarks>
    internal sealed class LatinRuns
    {
        // Private-use code points of plane 15: RTLTMPro classifies them as nothing (not a letter, not punctuation,
        // not Arabic) and passes each through as one unit, placed in the right-to-left flow like a word.
        private const int FirstPlaceholder = 0xF0000;
        private const int MaxRuns = 0xFFFD;

        private readonly List<string> _runs = new List<string>();
        private readonly StringBuilder _sb = new StringBuilder(256);

        public string Protect(string text)
        {
            _runs.Clear();
            foreach (char c in text)
                if (char.IsSurrogate(c)) return text;   // emoji etc.: leave RTLTMPro's handling as it is
            text = CloseTagsAtLineEnds(text);

            _sb.Clear();
            int lineStart = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && text[i] != '\n') continue;
                ProtectLine(text, lineStart, i);
                if (i < text.Length) _sb.Append('\n');
                lineStart = i + 1;
            }
            return _sb.ToString();
        }

        public string Restore(string stored)
        {
            if (_runs.Count == 0) return stored;
            var result = new StringBuilder(stored.Length + 64);
            for (int i = 0; i < stored.Length; i++)
            {
                if (char.IsHighSurrogate(stored[i]) && i + 1 < stored.Length && char.IsLowSurrogate(stored[i + 1]))
                {
                    int index = char.ConvertToUtf32(stored[i], stored[i + 1]) - FirstPlaceholder;
                    if (index >= 0 && index < _runs.Count)
                    {
                        AppendStoredForRightToLeft(result, _runs[index]);
                        i++;
                        continue;
                    }
                }
                result.Append(stored[i]);
            }
            return result.ToString();
        }

        private void ProtectLine(string text, int start, int end)
        {
            bool hasArabic = false;
            for (int i = start; i < end && !hasArabic; i++) hasArabic = Shaper.IsArabicLetter(text[i]);
            if (!hasArabic)
            {
                AddRun(text, start, end);
                return;
            }

            int i0 = start;
            while (i0 < end)
            {
                if (!IsLatin(text[i0]) || InsideTag(text, start, i0)) { _sb.Append(text[i0++]); continue; }

                // Extend to the last Latin character before Arabic or the line end, then over tags around the run.
                int last = i0;
                for (int k = i0; k < end && !Shaper.IsArabicLetter(text[k]); k++)
                {
                    int afterTag = TagEnd(text, k, end);
                    if (afterTag > k) { k = afterTag - 1; continue; }
                    if (IsLatin(text[k])) last = k;
                }
                int runStart = i0, runEnd = last + 1;
                while (TagEnd(text, runEnd, end) > runEnd) runEnd = TagEnd(text, runEnd, end);
                // A sign right before a number belongs to it: "-100", not "100-".
                if (char.IsDigit(text[runStart]) && runStart > start && IsSign(text[runStart - 1])
                    && (runStart - 1 == start || !IsLatin(text[runStart - 2])))
                {
                    _sb.Length--;
                    runStart--;
                }
                runStart = ExtendBackOverTags(text, start, runStart, _sb);

                AddRun(text, runStart, runEnd);
                i0 = runEnd;
            }
        }

        private void AddRun(string text, int start, int end)
        {
            if (end <= start) return;
            if (_runs.Count >= MaxRuns) { _sb.Append(text, start, end - start); return; }
            _sb.Append(char.ConvertFromUtf32(FirstPlaceholder + _runs.Count));
            _runs.Add(text.Substring(start, end - start));
        }

        // Tags written just before the run ("<b>from") belong to it: take them back out of the output.
        private static int ExtendBackOverTags(string text, int lineStart, int runStart, StringBuilder written)
        {
            int start = runStart;
            while (start > lineStart && text[start - 1] == '>')
            {
                int open = text.LastIndexOf('<', start - 1, start - lineStart);
                if (open < lineStart || TagEnd(text, open, start) != start) break;
                written.Length -= start - open;
                start = open;
            }
            return start;
        }

        /// <summary>
        /// Makes every line self-contained: a tag still open at a line break ("<color=#6A9955># comment\n</color>")
        /// is closed before the break and opened again after it. Each line is laid out right-to-left on its own,
        /// so a tag spanning lines would otherwise end up after the text it should style.
        /// Tags without a closing tag later in the text (sprite, br) are left alone.
        /// </summary>
        internal static string CloseTagsAtLineEnds(string text)
        {
            if (text.IndexOf('\n') < 0 || text.IndexOf('<') < 0) return text;

            var open = new List<string>();
            var sb = new StringBuilder(text.Length + 32);
            for (int i = 0; i < text.Length; i++)
            {
                int end = TagEnd(text, i, text.Length);
                if (end > i)
                {
                    string tag = text.Substring(i, end - i);
                    string name = TagName(tag);
                    if (tag[1] == '/')
                    {
                        int at = open.FindLastIndex(t => TagName(t) == name);
                        if (at >= 0) open.RemoveAt(at);
                    }
                    else if (text.IndexOf("</" + name + ">", end, System.StringComparison.OrdinalIgnoreCase) >= 0) open.Add(tag);
                    sb.Append(tag);
                    i = end - 1;
                    continue;
                }
                if (text[i] == '\n' && open.Count > 0)
                {
                    for (int k = open.Count - 1; k >= 0; k--) sb.Append("</").Append(TagName(open[k])).Append('>');
                    sb.Append('\n');
                    foreach (string tag in open) sb.Append(tag);
                    continue;
                }
                sb.Append(text[i]);
            }
            return sb.ToString();
        }

        // The run as TMP's right-to-left mode must store it to show it left to right.
        private static void AppendStoredForRightToLeft(StringBuilder result, string run)
        {
            var tokens = new List<string>();
            for (int i = 0; i < run.Length;)
            {
                int end = TagEnd(run, i, run.Length);
                if (end > i) { tokens.Add(run.Substring(i, end - i)); i = end; }
                else tokens.Add(run[i++].ToString());
            }

            // Pair openers with closers, so each can take the other's place once the order is reversed.
            var replacement = new string[tokens.Count];
            var open = new Stack<int>();
            for (int i = 0; i < tokens.Count; i++)
            {
                if (!IsTag(tokens[i])) continue;
                if (tokens[i][1] != '/') { open.Push(i); continue; }
                string name = TagName(tokens[i]);
                if (open.Count > 0 && TagName(tokens[open.Peek()]) == name)
                {
                    int opener = open.Pop();
                    replacement[opener] = tokens[i];
                    replacement[i] = tokens[opener];
                }
            }

            for (int i = tokens.Count - 1; i >= 0; i--)
                result.Append(replacement[i] ?? tokens[i]);
        }

        private static bool IsTag(string token) => token.Length > 2 && token[0] == '<';

        private static string TagName(string tag)
        {
            int from = tag[1] == '/' ? 2 : 1, to = from;
            while (to < tag.Length && tag[to] != '=' && tag[to] != '>' && tag[to] != ' ') to++;
            return tag.Substring(from, to - from).ToLowerInvariant();
        }

        // End index (exclusive) of a rich-text tag starting at index, or index itself when there is none.
        private static int TagEnd(string text, int index, int end)
        {
            if (index >= end || text[index] != '<' || index + 1 >= end) return index;
            char first = text[index + 1];
            if (!char.IsLetter(first) && first != '/' && first != '#') return index;
            for (int k = index + 1; k < end; k++)
            {
                if (text[k] == '>') return k + 1;
                if (text[k] == '<') return index;
            }
            return index;
        }

        private static bool InsideTag(string text, int lineStart, int index)
        {
            for (int k = index - 1; k >= lineStart; k--)
            {
                if (text[k] == '>') return false;
                if (text[k] == '<') return TagEnd(text, k, text.Length) > index;
            }
            return false;
        }

        private static bool IsSign(char c) => c == '-' || c == '+' || c == '−';

        private static bool IsLatin(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
    }
}
