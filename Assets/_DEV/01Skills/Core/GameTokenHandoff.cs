// The same file runs in 01 Skills and in every robot game (Endless Tunnel, Zig-Zag, Glow Tag). Keep the copies
// identical: the file name, place, format and DPAPI purpose are the contract (2026-11-26).
using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ZeroOne.Interop
{
    /// <summary>
    /// Hands the player's token to a robot game without putting it on the command line, where any program can read it
    /// (Task Manager's "Command line" column, crash reports, logs). 01 Skills writes the token to
    /// <c>%LOCALAPPDATA%\Zero1 Digital Skills\game-token.dat</c>, encrypted for this Windows user, right before it starts
    /// the game with <c>--tokenFile="&lt;that path&gt;"</c>. The game reads it once, at start, and deletes it.
    /// A guest gets no file and no argument: no token.
    /// </summary>
    public static class GameTokenHandoff
    {
        public const string ArgKey = "tokenFile";
        public const string Purpose = "ZeroOne.GameToken.v1";
        public const string FileName = "game-token.dat";

        /// <summary>Written right before the game starts: an older file was not written for this start.</summary>
        public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(10);

        public static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Zero1 Digital Skills", FileName);

        [Serializable]
        sealed class TokenFile
        {
            public int version = 1;
            public string token = "";
            public string writtenUtc = "";
        }

        /// <summary>
        /// 01 Skills' side. Writes the token and returns the argument for the game's command line. An empty token (a guest)
        /// removes any old file and returns "".
        /// </summary>
        public static string Write(string path, string token, ISecretProtector protector, DateTime utcNow)
        {
            Clear(path);
            if (string.IsNullOrEmpty(token)) return "";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string json = JsonUtility.ToJson(new TokenFile { token = token, writtenUtc = utcNow.ToString("o", CultureInfo.InvariantCulture) });
                File.WriteAllBytes(path, protector.Protect(Encoding.UTF8.GetBytes(json)));
                return $"--{ArgKey}=\"{path}\"";
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameTokenHandoff] Could not write the token file: {ex.Message}");
                Clear(path);
                return "";
            }
        }

        /// <summary>
        /// The game's side. <paramref name="argumentPath"/> is the value of <c>--tokenFile</c> (empty when it is missing).
        /// Returns the token, or "" for a guest, a file that is missing, old or unreadable, or a path that is not
        /// <paramref name="expectedPath"/> (nothing outside that one file is ever read or deleted). Reads once: the file is
        /// deleted.
        /// </summary>
        public static string Take(string argumentPath, string expectedPath, ISecretProtector protector, DateTime utcNow)
        {
            if (string.IsNullOrEmpty(argumentPath) || !SamePath(argumentPath, expectedPath)) return "";
            try
            {
                if (!File.Exists(expectedPath)) return "";
                byte[] plain = protector.Unprotect(File.ReadAllBytes(expectedPath));
                var file = JsonUtility.FromJson<TokenFile>(Encoding.UTF8.GetString(plain));
                if (file == null || file.version < 1 || string.IsNullOrEmpty(file.token)) return "";
                return IsFresh(file.writtenUtc, utcNow) ? file.token : "";
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameTokenHandoff] Could not read the token file: {ex.Message}");
                return "";
            }
            finally
            {
                Clear(expectedPath);
            }
        }

        /// <summary>The game's side, in one call: <c>GameTokenHandoff.Take(LaunchArgs.Get(GameTokenHandoff.ArgKey, ""))</c>.</summary>
        public static string Take(string argumentPath) =>
            Take(argumentPath, DefaultPath, new DpapiSecretProtector(Purpose), DateTime.UtcNow);

        public static void Clear(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameTokenHandoff] Could not delete the token file: {ex.Message}");
            }
        }

        static bool IsFresh(string writtenUtc, DateTime utcNow) =>
            DateTime.TryParse(writtenUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var written)
            && (utcNow - written).Duration() <= MaxAge;

        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }
    }
}
