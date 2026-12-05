using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using LocalizationExtras;

namespace LocalizationExtras.Editor
{
    // Tools > Localization > Prepare Localization Upload: checks the project's sheet (Check Sheet, and as the game will), then writes
    // the next numbered sheet and version.json to Builds/Localization Upload, for the CDN folder RemoteStringsUpdater
    // reads. The next number is the live one plus one, read from the CDN, so no counter is kept here. Each version has
    // its own sheet name, so the CDN never serves an old copy; only version.json must not be cached.
    static class RemoteStringsPublisher
    {
        const string UploadFolder = "Builds/Localization Upload";
        const string SheetPath = "Assets/LocalizationKit/GameLocalization.csv";

        [MenuItem("Tools/Localization/Prepare Localization Upload")]
        static void Prepare()
        {
            if (string.IsNullOrEmpty(RemoteStringsUpdater.BaseUrl))
            {
                Debug.LogError("[Remote text] No CDN folder set: fill CDN Folder Url in Tools > Localization > Remote Text Settings first.");
                return;
            }
            string csv = File.ReadAllText(SheetPath);
            var errors = SheetErrors(csv);
            if (errors.Length > 0)
            {
                Debug.LogError("[Remote text] The sheet has errors, fix them first:\n  " + string.Join("\n  ", errors));
                return;
            }
            if (!TryReadLiveVersion(out int live)) return;

            int next = live + 1;
            string sheetName = RemoteStringsUpdater.SheetName(next);
            Directory.CreateDirectory(UploadFolder);
            foreach (string old in Directory.GetFiles(UploadFolder)) File.Delete(old);
            File.Copy(SheetPath, Path.Combine(UploadFolder, sheetName));
            var info = new RemoteStringsUpdater.VersionInfo { version = RemoteStringsUpdater.VersionName(next), file = sheetName };
            File.WriteAllText(Path.Combine(UploadFolder, RemoteStringsUpdater.VersionFile), JsonUtility.ToJson(info, true));

            int rows = RemoteStrings.Merge(csv, csv).Used;
            Debug.Log($"[Remote text] {info.version} ready in {Path.GetFullPath(UploadFolder)} ({rows} rows; live now: " +
                      $"{(live == 0 ? "nothing" : RemoteStringsUpdater.VersionName(live))}).\n" +
                      $"Upload {sheetName} first, then {RemoteStringsUpdater.VersionFile} with the metadata Cache-Control: no-cache, " +
                      $"to {RemoteStringsUpdater.BaseUrl}. Run Tools > Localization > Fill Arabic Font too, so the next build has the new letters.");
            EditorUtility.RevealInFinder(Path.Combine(UploadFolder, RemoteStringsUpdater.VersionFile));
        }

        // The kit's Check Sheet errors, through its internal check (the menu item opens a dialog).
        static string[] SheetErrors(string csv)
        {
            var check = System.Type.GetType("ZeroOne.LocalizationKit.Editor.SheetCheck, ZeroOne.LocalizationKit.Editor");
            object report = check.GetMethod("Check", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Invoke(null, new object[] { csv });
            return ((System.Collections.Generic.List<string>)report.GetType().GetField("Errors").GetValue(report)).ToArray();
        }

        // The version on the CDN now: 0 when there is none yet (S3 answers 403 or 404 for a missing file).
        static bool TryReadLiveVersion(out int live)
        {
            live = 0;
            using var request = UnityWebRequest.Get(RemoteStringsUpdater.BaseUrl + RemoteStringsUpdater.VersionFile + "?t=" + System.DateTime.UtcNow.Ticks);
            request.timeout = 15;
            var operation = request.SendWebRequest();
            while (!operation.isDone) System.Threading.Thread.Sleep(20);
            if (request.responseCode == 403 || request.responseCode == 404) return true;
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[Remote text] Could not read the live version.json ({request.error}).");
                return false;
            }
            var info = JsonUtility.FromJson<RemoteStringsUpdater.VersionInfo>(request.downloadHandler.text);
            live = RemoteStringsUpdater.VersionNumber(info?.version);
            return true;
        }

        const string SettingsFolder = "Assets/Extras/Resources";

        // Opens the CDN link + "Read From CDN" checkbox in the Inspector (creates the asset the first time).
        [MenuItem("Tools/Localization/Remote Text Settings")]
        static void OpenSettings()
        {
            string path = $"{SettingsFolder}/{RemoteTextSettings.AssetName}.asset";
            var settings = AssetDatabase.LoadAssetAtPath<RemoteTextSettings>(path);
            if (settings == null)
            {
                Directory.CreateDirectory(SettingsFolder);
                settings = ScriptableObject.CreateInstance<RemoteTextSettings>();
                AssetDatabase.CreateAsset(settings, path);
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }
    }
}
