using System;
using UnityEngine;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// The game's language: English or Arabic. The only class that knows where it comes from.
    /// Read once from <c>--lang=en|ar</c> before the first scene loads, so the first screen is already right.
    /// Arabic is used only when <see cref="LocalizationKitSettings.ArabicReady"/> is on (or the Editor test switch is).
    /// </summary>
    public static class GameLanguage
    {
        public const string English = "en";
        public const string Arabic = "ar";

        /// <summary>Raised after <see cref="Set"/> changes the language. Labels and mirrors redraw on it.</summary>
        public static event Action Changed;

        public static bool IsArabic { get; private set; }

        /// <summary>"en" or "ar": the language in use.</summary>
        public static string Code => IsArabic ? Arabic : English;

        /// <summary>What the command line asked for, before the Arabic Ready gate.</summary>
        public static string Requested { get; private set; } = English;

        // Runs also when Domain Reload is off (Enter Play Mode options), so nothing leaks from the last Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Changed = null;
            IsArabic = false;
            Requested = English;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            Requested = Normalize(CommandLine.Get("lang"));
            bool arabic = Requested == Arabic && LocalizationKitSettings.Instance.ArabicReady;
#if UNITY_EDITOR
            if (EditorTestArabic) arabic = true;
#endif
            if (Requested == Arabic && !arabic)
                Debug.Log("[LocalizationKit] Started with --lang=ar, but Arabic Ready is off in LocalizationKitSettings: staying in English.");
            IsArabic = arabic;
        }

        /// <summary>For an in-game language menu, if the game has one. The command line gives the start value.</summary>
        public static void Set(bool arabic)
        {
            if (IsArabic == arabic) return;
            IsArabic = arabic;
            Changed?.Invoke();
        }

        /// <summary>"ar", "AR", "ar-SA", "arabic" → "ar". Anything else, or nothing → "en".</summary>
        public static string Normalize(string code)
        {
            string c = (code ?? "").Trim().ToLowerInvariant();
            return c == "ar" || c.StartsWith("ar-") || c.StartsWith("ar_") || c == "arabic" ? Arabic : English;
        }

#if UNITY_EDITOR
        public const string EditorTestArabicKey = "ZeroOne.LocalizationKit.EditorTestArabic";

        /// <summary>Play mode has no launcher: this Editor-only switch (per machine) starts Play in Arabic.</summary>
        public static bool EditorTestArabic
        {
            get => UnityEditor.EditorPrefs.GetBool(EditorTestArabicKey, false);
            set => UnityEditor.EditorPrefs.SetBool(EditorTestArabicKey, value);
        }
#endif
    }
}
