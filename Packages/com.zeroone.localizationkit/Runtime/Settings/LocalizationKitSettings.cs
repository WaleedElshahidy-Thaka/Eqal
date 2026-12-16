using UnityEngine;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// The game's own localization settings. One asset, at <c>Resources/LocalizationKitSettings</c>; created by
    /// Tools → Localization Kit → Set Up Project. Without it the game runs in English with no sheet.
    /// </summary>
    public sealed class LocalizationKitSettings : ScriptableObject
    {
        public const string ResourcesName = "LocalizationKitSettings";

        [Tooltip("Off until the \"Done when\" checklist passes: the game stays English even when started with --lang=ar. " +
                 "The Editor test switch (Tools → Localization Kit → Test In Arabic) ignores it.")]
        [SerializeField] private bool arabicReady;

        [Tooltip("The translation sheet, CSV UTF-8: textID,English,Arabic,Status,Context,Notes")]
        [SerializeField] private TextAsset sheet;

        public bool ArabicReady => arabicReady;
        public TextAsset Sheet => sheet;

        private static LocalizationKitSettings _instance;

        public static LocalizationKitSettings Instance
        {
            get
            {
                if (_instance != null) return _instance;
                _instance = Resources.Load<LocalizationKitSettings>(ResourcesName);
                if (_instance == null)
                {
                    _instance = CreateInstance<LocalizationKitSettings>();
                    _instance.hideFlags = HideFlags.DontSave;
                    Debug.LogWarning("[LocalizationKit] No Resources/" + ResourcesName + " asset: English only, no sheet. " +
                                     "Run Tools → Localization Kit → Set Up Project.");
                }
                return _instance;
            }
        }

        /// <summary>For tests: use these values instead of the project's asset. Null goes back to the asset.</summary>
        internal static void Override(LocalizationKitSettings settings) => _instance = settings;

        internal static LocalizationKitSettings CreateForTests(bool arabicReady, TextAsset sheet)
        {
            var settings = CreateInstance<LocalizationKitSettings>();
            settings.hideFlags = HideFlags.DontSave;
            settings.arabicReady = arabicReady;
            settings.sheet = sheet;
            return settings;
        }
    }
}
