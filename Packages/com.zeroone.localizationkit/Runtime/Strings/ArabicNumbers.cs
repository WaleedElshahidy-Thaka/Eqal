using System;
using System.Globalization;
using System.Text;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Arabic digits for values. Only formatted <em>values</em> are converted (the <c>{0}</c> arguments of
    /// <see cref="Loc.Format"/>); digits written in the text itself, like "WRO 2026" or "EV3", stay as written.
    /// Values are always formatted with the invariant culture first, so no PC writes "4,99".
    /// </summary>
    public static class ArabicNumbers
    {
        /// <summary>Format provider for <c>string.Format</c>: numbers come out in Arabic digits, anything else unchanged.</summary>
        public static IFormatProvider Provider { get; } = new ArabicDigitsFormatter();

        /// <summary>0-9 → ٠-٩; a '.' between digits → '٫'; a ',' between digits → '٬'; a '%' after a digit → '٪'.</summary>
        public static string ToArabicDigits(string western)
        {
            if (string.IsNullOrEmpty(western)) return western ?? "";
            var sb = new StringBuilder(western.Length);
            for (int i = 0; i < western.Length; i++)
            {
                char c = western[i];
                bool afterDigit = i > 0 && IsDigit(western[i - 1]);
                bool beforeDigit = i + 1 < western.Length && IsDigit(western[i + 1]);
                if (c >= '0' && c <= '9') sb.Append((char)('٠' + (c - '0')));
                else if (c == '.' && afterDigit && beforeDigit) sb.Append('٫');
                else if (c == ',' && afterDigit && beforeDigit) sb.Append('٬');
                else if (c == '%' && afterDigit) sb.Append('٪');
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static bool IsDigit(char c) => (c >= '0' && c <= '9') || (c >= '٠' && c <= '٩');

        internal static bool IsNumber(object value) =>
            value is byte || value is sbyte || value is short || value is ushort || value is int || value is uint ||
            value is long || value is ulong || value is float || value is double || value is decimal;

        private sealed class ArabicDigitsFormatter : IFormatProvider, ICustomFormatter
        {
            public object GetFormat(Type formatType) =>
                formatType == typeof(ICustomFormatter) ? this : CultureInfo.InvariantCulture.GetFormat(formatType);

            public string Format(string format, object arg, IFormatProvider formatProvider)
            {
                if (arg is IFormattable formattable)
                {
                    string text = formattable.ToString(format, CultureInfo.InvariantCulture);
                    return IsNumber(arg) ? ToArabicDigits(text) : text;
                }
                return arg?.ToString() ?? "";
            }
        }
    }
}
