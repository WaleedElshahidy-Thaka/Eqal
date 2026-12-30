using UnityEngine;

namespace LocalizationExtras
{
    // Where the game's text comes from: the sheet built into the game (local), or the newest sheet on the CDN
    // (RemoteStringsUpdater). Edit it in the Inspector: Tools > Localization > Remote Text Settings.
    // Lives in a Resources folder because the updater starts before the first scene loads.
    [CreateAssetMenu(fileName = AssetName, menuName = "Localization/Remote Text Settings")]
    public sealed class RemoteTextSettings : ScriptableObject
    {
        public const string AssetName = "RemoteTextSettings";

        [Tooltip("The CDN folder that holds version.json and the sheets, e.g. https://cdn.example.com/glowtag/localization/ " +
                 "(a missing '/' at the end is added). Empty: the text is always read locally.")]
        [SerializeField] string cdnFolderUrl = "";

        [Tooltip("On: use the newest sheet from the CDN folder above (falls back to the built-in text when offline). " +
                 "Off: read the text locally, from the sheet built into the game. Also applies in the Editor's Play mode.")]
        [SerializeField] bool readFromCdn;

        static RemoteTextSettings instance;

        public static RemoteTextSettings Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<RemoteTextSettings>(AssetName);
                if (instance == null) instance = CreateInstance<RemoteTextSettings>();   // no asset: local text
                return instance;
            }
        }

        /// <summary>For the ZER01 Android app, whose Resources don't hold this game's settings. Null: the usual lookup.</summary>
        public static void Use(RemoteTextSettings settings) => instance = settings;

        /// <summary>The CDN folder, ending in '/', or "" when none is set.</summary>
        public string FolderUrl
        {
            get
            {
                string url = (cdnFolderUrl ?? "").Trim();
                return url.Length == 0 || url.EndsWith("/") ? url : url + "/";
            }
        }

        /// <summary>True when the text should come from the CDN: the box is ticked and a folder is set.</summary>
        public bool ReadFromCdn => readFromCdn && FolderUrl.Length > 0;
    }
}
