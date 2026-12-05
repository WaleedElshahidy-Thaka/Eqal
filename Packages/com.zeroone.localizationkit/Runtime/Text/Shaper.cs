using System.Text;
using ZeroOne.LocalizationKit.Rtl;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Joins Arabic letters and lays text out for TMP's right-to-left mode, using RTLTMPro's shaping core.
    /// Pure C#, main thread only (the core uses static buffers). Use it through <see cref="ArabicText"/>.
    /// </summary>
    /// <remarks>
    /// Settings, and why (verified on RTLTMPro 4.0.0 in 01 Skills):
    /// - farsi = false: otherwise Persian digits (۴) and Persian Yeh/Kaf forms replace Arabic ones.
    /// - preserveNumbers = true: Latin words and Western digits keep their order and are never converted (WRO 2026, EV3).
    /// - With preserveNumbers = true RTLTMPro treats Arabic digits as letters and lays them out right to left
    ///   ("١٢٣" shows as "٣٢١"), so each Arabic number run is reversed first and RTLTMPro's reversal undoes it.
    /// - Latin runs with punctuation ("a, b") are taken out before shaping and put back after (<see cref="LatinRuns"/>).
    /// - Isolated presentation forms are mapped back to base letters (same glyph): many fonts, Tajawal included, omit them.
    /// - Any Arabic letter makes text right-to-left. RTLTMPro's own check looks only at the first letter.
    /// </remarks>
    internal sealed class Shaper
    {
        private const char ArabicDecimalSeparator = '٫';
        private const char ArabicThousandsSeparator = '٬';

        private readonly FastStringBuilder _output;
        private readonly StringBuilder _prepared = new StringBuilder(256);
        private readonly LatinRuns _latinRuns = new LatinRuns();

        public Shaper(int bufferSize = RTLSupport.DefaultBufferSize)
        {
            _output = new FastStringBuilder(bufferSize);
        }

        /// <summary>Text ready for a TMP label with <c>isRightToLeftText = true</c>. Text without Arabic letters is returned as is.</summary>
        public string Shape(string text)
        {
            if (string.IsNullOrEmpty(text) || !ContainsArabicLetter(text)) return text ?? "";

            _output.Clear();
            RTLSupport.FixRTL(_latinRuns.Protect(ReverseArabicNumberRuns(text)), _output,
                farsi: false, fixTextTags: true, preserveNumbers: true);
            _output.Reverse();
            return UseBaseLettersForIsolatedForms(_latinRuns.Restore(_output.ToString()));
        }

        /// <summary>An Arabic letter (not an Arabic digit): what makes text right-to-left.</summary>
        internal static bool IsArabicLetter(char c) => TextUtils.IsRTLCharacter(c) && !IsArabicDigit(c);

        internal static bool ContainsArabicLetter(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (char c in text)
                if (IsArabicLetter(c)) return true;
            return false;
        }

        private static readonly (char isolated, char baseLetter)[] IsolatedForms =
        {
            ('ﺀ', 'ء'), ('ﺁ', 'آ'), ('ﺃ', 'أ'), ('ﺅ', 'ؤ'),
            ('ﺇ', 'إ'), ('ﺉ', 'ئ'), ('ﺍ', 'ا'), ('ﺏ', 'ب'),
            ('ﺓ', 'ة'), ('ﺕ', 'ت'), ('ﺙ', 'ث'), ('ﺝ', 'ج'),
            ('ﺡ', 'ح'), ('ﺥ', 'خ'), ('ﺩ', 'د'), ('ﺫ', 'ذ'),
            ('ﺭ', 'ر'), ('ﺯ', 'ز'), ('ﺱ', 'س'), ('ﺵ', 'ش'),
            ('ﺹ', 'ص'), ('ﺽ', 'ض'), ('ﻁ', 'ط'), ('ﻅ', 'ظ'),
            ('ﻉ', 'ع'), ('ﻍ', 'غ'), ('ﻑ', 'ف'), ('ﻕ', 'ق'),
            ('ﻙ', 'ك'), ('ﻝ', 'ل'), ('ﻡ', 'م'), ('ﻥ', 'ن'),
            ('ﻩ', 'ه'), ('ﻭ', 'و'), ('ﻯ', 'ى'), ('ﻱ', 'ي'),
        };

        private const char IsolatedFormsStart = 'ﺀ';
        private static readonly char[] IsolatedToBase = BuildIsolatedLookup();

        private static char[] BuildIsolatedLookup()
        {
            var lookup = new char['ﻱ' - IsolatedFormsStart + 1];
            foreach (var (isolated, baseLetter) in IsolatedForms)
                lookup[isolated - IsolatedFormsStart] = baseLetter;
            return lookup;
        }

        private static string UseBaseLettersForIsolatedForms(string shaped)
        {
            char[] chars = null;
            for (int i = 0; i < shaped.Length; i++)
            {
                int index = shaped[i] - IsolatedFormsStart;
                if (index < 0 || index >= IsolatedToBase.Length || IsolatedToBase[index] == '\0') continue;
                chars ??= shaped.ToCharArray();
                chars[i] = IsolatedToBase[index];
            }
            return chars == null ? shaped : new string(chars);
        }

        private string ReverseArabicNumberRuns(string text)
        {
            _prepared.Clear();
            int i = 0;
            while (i < text.Length)
            {
                if (!IsArabicDigit(text[i]))
                {
                    _prepared.Append(text[i++]);
                    continue;
                }
                int end = i;
                while (end < text.Length && IsNumberRunChar(text, end)) end++;
                for (int k = end - 1; k >= i; k--) _prepared.Append(text[k]);
                i = end;
            }
            return _prepared.ToString();
        }

        // A run is digits plus any separator between two digits ("٣٠٫٩٩", "١٢,٠٠٠"), dates ("٢٥/١١/٢٠٢٦") and times ("٠٤:٢٧").
        private static bool IsNumberRunChar(string text, int index)
        {
            char c = text[index];
            if (IsArabicDigit(c)) return true;
            return IsNumberSeparator(c) && index + 1 < text.Length && IsArabicDigit(text[index + 1]);
        }

        private static bool IsNumberSeparator(char c) =>
            c == ArabicDecimalSeparator || c == ArabicThousandsSeparator || c == ',' || c == '.' || c == '/' || c == ':' || c == '-';

        private static bool IsArabicDigit(char c) => c >= '٠' && c <= '٩';
    }
}
