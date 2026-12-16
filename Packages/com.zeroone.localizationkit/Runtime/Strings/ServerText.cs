namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Text that comes from a server with Arabic beside English (<c>title</c> / <c>title_ar</c>,
    /// <c>message</c> / <c>message_ar</c>): the Arabic one in Arabic, the English one when the Arabic is empty.
    /// </summary>
    public static class ServerText
    {
        public static string Pick(string english, string arabic) => Pick(english, arabic, GameLanguage.IsArabic);

        public static string Pick(string english, string arabic, bool arabicLanguage) =>
            arabicLanguage && !string.IsNullOrWhiteSpace(arabic) ? arabic : english;
    }
}
