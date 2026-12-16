using System;
using TMPro;
using UnityEngine;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Keeps a TMP label in the current language and redraws it when the language changes.
    /// In a scene: set <see cref="Key"/> in the Inspector. From code: <c>label.ShowLocalized("key", value)</c>, or
    /// <c>label.ShowLocalized(() =&gt; ServerText.Pick(item.title, item.title_ar))</c> for text that isn't a key.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    [DisallowMultipleComponent]
    [AddComponentMenu("Localization Kit/Localized Label")]
    public sealed class LocalizedLabel : MonoBehaviour
    {
        [Tooltip("textID in the translation sheet.")]
        [SerializeField] private string key = "";

        private TMP_Text _label;
        private object[] _args;
        private Func<string> _source;

        public string Key
        {
            get => key;
            set => Show(value);
        }

        /// <summary>Shows a sheet key, with optional <c>{0}</c> values.</summary>
        public void Show(string textKey, params object[] args)
        {
            key = textKey ?? "";
            _args = args != null && args.Length > 0 ? args : null;
            _source = null;
            Refresh();
        }

        /// <summary>Shows text built by code (server text, names, joined keys). Called again on a language change.</summary>
        public void Show(Func<string> source)
        {
            key = "";
            _args = null;
            _source = source;
            Refresh();
        }

        private void OnEnable()
        {
            GameLanguage.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => GameLanguage.Changed -= Refresh;

        /// <summary>Draws the text again. Runs by itself on enable and on a language change.</summary>
        public void Refresh()
        {
            if (!isActiveAndEnabled) return;   // OnEnable draws it
            if (_label == null) _label = GetComponent<TMP_Text>();

            if (_source != null) ArabicText.Set(_label, _source() ?? "");
            else if (!string.IsNullOrEmpty(key)) ArabicText.Set(_label, _args == null ? Loc.Get(key) : Loc.Format(key, _args));
        }
    }

    public static class LocalizedLabelExtensions
    {
        /// <summary>Shows a sheet key on this label and keeps it in the current language.</summary>
        public static LocalizedLabel ShowLocalized(this TMP_Text label, string key, params object[] args)
        {
            LocalizedLabel localized = Of(label);
            localized.Show(key, args);
            return localized;
        }

        /// <summary>Shows text built by code on this label; the function runs again on a language change.</summary>
        public static LocalizedLabel ShowLocalized(this TMP_Text label, Func<string> text)
        {
            LocalizedLabel localized = Of(label);
            localized.Show(text);
            return localized;
        }

        private static LocalizedLabel Of(TMP_Text label) =>
            label.TryGetComponent(out LocalizedLabel localized) ? localized : label.gameObject.AddComponent<LocalizedLabel>();
    }
}
