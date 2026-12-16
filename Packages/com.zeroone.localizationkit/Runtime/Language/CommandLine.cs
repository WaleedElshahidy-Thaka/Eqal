using System;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Reads <c>--key=value</c> (or <c>-key=value</c>) from the command line the game was started with.
    /// The key is case-insensitive; the value is trimmed and unquoted. Works whoever starts the game (the 01 Launcher,
    /// 01 Skills, a shortcut), so the kit depends on no launcher code.
    /// </summary>
    public static class CommandLine
    {
        public static string Get(string key, string fallback = "") => Get(Environment.GetCommandLineArgs(), key, fallback);

        public static string Get(string[] args, string key, string fallback = "")
        {
            if (args == null || string.IsNullOrEmpty(key)) return fallback;
            foreach (string raw in args)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                string arg = raw.TrimStart('-');
                int dashes = raw.Length - arg.Length;
                if (dashes < 1 || dashes > 2) continue;
                if (arg.Length <= key.Length || arg[key.Length] != '=') continue;
                if (!arg.StartsWith(key, StringComparison.OrdinalIgnoreCase)) continue;
                return arg.Substring(key.Length + 1).Trim().Trim('"');
            }
            return fallback;
        }
    }
}
