using System;
using System.Collections;
using System.IO;
using System.Text;
using Thaka.Eqal;
using UnityEngine;
using UnityEngine.Networking;
using ZeroOne.LocalizationKit;

namespace LocalizationExtras
{
    // Keeps the game's text up to date from the CDN, as 01 Skills does: a tiny version.json names the current sheet,
    // and the sheet is downloaded only when that differs from the saved one. Files come from
    // Tools > Localization > Prepare Localization Upload. At start-up the last downloaded sheet is used at once (before the first scene,
    // so no label shows the old text first), then the check runs in the background and a new sheet is used as soon as
    // it arrives. No internet or no file: the text stays as it is.
    public sealed class RemoteStringsUpdater : MonoBehaviour
    {
        // Your CDN folder holding version.json and the sheets, ending in '/'. Empty: no remote text.
        // Set in the Inspector: RemoteTextSettings (Tools > Localization > Remote Text Settings).
        public static string BaseUrl => RemoteTextSettings.Instance.FolderUrl;
        public const string VersionFile = "version_1.json";
        const int TimeoutSeconds = 15;

        [Serializable]
        public sealed class VersionInfo
        {
            public string version;
            public string file;      // the sheet of that version, a new name each time so CDN caches never serve an old one
        }

        // Other games in the ZER01 Android app keep their sheets in "Localization" too.
        static string CacheFolder => Path.Combine(Application.persistentDataPath, EqalGame.Hosted ? "Localization/EQAL" : "Localization");
        static string CachedSheet => Path.Combine(CacheFolder, "remote_strings.csv");
        static string CachedVersion => Path.Combine(CacheFolder, "remote_strings_version.txt");

        string cachedVersion;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (!EqalGame.Hosted) Begin();
        }

        // Inside the ZER01 app: from when the base scene opens (GameAssets) until it closes.
        public static void Begin()
        {
            // Read From CDN off (or no folder set): the text is read locally, from the sheet built into the game.
            if (!RemoteTextSettings.Instance.ReadFromCdn || Application.isBatchMode) return;
            var host = new GameObject("Remote Strings") { hideFlags = HideFlags.HideInHierarchy };
            if (!EqalGame.Hosted) DontDestroyOnLoad(host);
            host.AddComponent<RemoteStringsUpdater>().cachedVersion = UseCachedSheet();
        }

        IEnumerator Start()
        {
            // The query only gets past caches between us and the CDN; version.json itself is uploaded with no-cache.
            using var versionRequest = UnityWebRequest.Get(BaseUrl + VersionFile + "?t=" + DateTime.UtcNow.Ticks);
            versionRequest.timeout = TimeoutSeconds;
            yield return versionRequest.SendWebRequest();
            if (versionRequest.result != UnityWebRequest.Result.Success)
            {
                Debug.Log($"[Remote text] No version file ({versionRequest.error}); using {Describe(cachedVersion)}.");
                yield break;
            }
            VersionInfo info = Parse(versionRequest.downloadHandler.text);
            if (info == null || info.version == cachedVersion) yield break;

            using var sheetRequest = UnityWebRequest.Get(BaseUrl + info.file);
            sheetRequest.timeout = TimeoutSeconds;
            yield return sheetRequest.SendWebRequest();
            if (sheetRequest.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[Remote text] Could not download {info.file} ({sheetRequest.error}).");
                yield break;
            }

            string csv = Encoding.UTF8.GetString(sheetRequest.downloadHandler.data);
            RemoteStrings.Result result = RemoteStrings.Apply(BuiltInSheet, csv);
            if (!result.IsSheet)
            {
                Debug.LogWarning($"[Remote text] {info.file} is not a sheet; using {Describe(cachedVersion)}.");
                yield break;
            }
            Save(csv, info.version);
            cachedVersion = info.version;
            Debug.Log($"[Remote text] {info.version}: {result.Used} rows in use, {result.Skipped.Count} skipped." +
                      (result.Skipped.Count > 0 ? "\n  " + string.Join("\n  ", result.Skipped) : ""));
        }

        static string BuiltInSheet
        {
            get
            {
                TextAsset sheet = EqalGame.Hosted ? GameAssets.Sheet : LocalizationKitSettings.Instance.Sheet;
                return sheet != null ? sheet.text : "";
            }
        }

        // The saved sheet, in use before the first scene. Returns its version, or null.
        static string UseCachedSheet()
        {
            try
            {
                if (!File.Exists(CachedSheet) || !File.Exists(CachedVersion)) return null;
                if (!RemoteStrings.Apply(BuiltInSheet, File.ReadAllText(CachedSheet, Encoding.UTF8)).IsSheet) return null;
                return File.ReadAllText(CachedVersion).Trim();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Remote text] Saved sheet not readable ({e.Message}).");
                return null;
            }
        }

        static void Save(string csv, string version)
        {
            try
            {
                Directory.CreateDirectory(CacheFolder);
                File.WriteAllText(CachedSheet, csv, new UTF8Encoding(false));
                File.WriteAllText(CachedVersion, version);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Remote text] Could not save the sheet ({e.Message}); it is used this session only.");
            }
        }

        static VersionInfo Parse(string json)
        {
            try
            {
                var info = JsonUtility.FromJson<VersionInfo>(json);
                if (info != null && !string.IsNullOrEmpty(info.version) && !string.IsNullOrEmpty(info.file)) return info;
            }
            catch (ArgumentException) { }
            Debug.LogWarning("[Remote text] version.json is not readable.");
            return null;
        }

        static string Describe(string version) => version == null ? "the built-in text" : $"the saved text {version}";

        // "V7" → 7; anything else → 0.
        public static int VersionNumber(string version) =>
            !string.IsNullOrEmpty(version) && (version[0] == 'V' || version[0] == 'v') && int.TryParse(version.Substring(1), out int n) && n > 0 ? n : 0;

        public static string VersionName(int number) => "V" + number;

        public static string SheetName(int number) => $"GameLocalization_V{number}.csv";
    }
}
