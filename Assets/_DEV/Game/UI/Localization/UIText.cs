using TMPro;
using UnityEngine;
using ZeroOne.LocalizationKit;

// Every piece of UI text the game writes from code goes through here, so it shows in the player's language
// and Arabic comes out joined and right to left (01 Localization Kit).
//
//   Text      - Assets/LocalizationKit/GameLocalization.csv (textID, English, Arabic ...). Edit words there,
//               not in code or the Inspector.
//   Get       - a key's text                       UIText.Get("hud_time")
//   Format    - a key with {0} values              UIText.Format("score_pts", score)   (Arabic digits in Arabic)
//   Number    - numbers with no words              UIText.Number("{0}:{1:00}", m, s)   (Loc.FormatText)
//   SetKey    - a key on a label                   -> label.ShowLocalized(key)
//   SetFormat - a key with {0} values on a label   -> label.ShowLocalized(key, args)
//   Set       - any text built by code on a label  -> label.ShowLocalized(() => text)
//               Player names go through it too: an Arabic name must be joined in English as well.
//
// The three setters use the kit's label.ShowLocalized (README: "Labels set by code"), which puts a Localized Label
// on the label at run time and keeps it drawn in the current language. They only touch the label when what it shows
// changed, so they are safe to call every frame. Never put a Localized Label on these labels in the scene.
//
// Never write label.text = ... for anything a player reads: Arabic set that way comes out as separate,
// backwards letters.
public static class UIText
{
    public static bool IsArabic => GameLanguage.IsArabic;

    public static string Get(string key) => Loc.Get(key);

    public static string Format(string key, params object[] args) => Loc.Format(key, args);

    public static string Number(string pattern, params object[] args) => Loc.FormatText(pattern, args);

    // A key's text with {0} swapped for any text (a coloured name), not formatted, so braces in it are safe.
    public static string Insert(string key, string value) => Loc.Get(key).Replace("{0}", value ?? "");

    public static void Set(TMP_Text label, string text)
    {
        text ??= "";
        if (Unchanged(label, "t|" + text)) return;
        label.ShowLocalized(() => text);
    }

    public static void SetKey(TMP_Text label, string key)
    {
        if (Unchanged(label, "k|" + key)) return;
        label.ShowLocalized(key);
    }

    public static void SetFormat(TMP_Text label, string key, params object[] args)
    {
        if (Unchanged(label, "f|" + key + "|" + string.Join("|", args ?? new object[0]))) return;
        label.ShowLocalized(key, args);
    }

    // True when the label already shows this (or there's no label); otherwise remembers it.
    static bool Unchanged(TMP_Text label, string what)
    {
        if (label == null) return true;
        if (!label.TryGetComponent(out UITextState state))
        {
            state = label.gameObject.AddComponent<UITextState>();
            // Never saved: it's only a cache, and a saved one puts an inline script copy into the scene
            // (the class lives in UIText.cs, not UITextState.cs).
            state.hideFlags = HideFlags.HideInInspector | HideFlags.DontSaveInEditor;
        }
        else if (state.shown == what)
        {
            return true;
        }
        state.shown = what;
        return false;
    }
}

// What UIText last put on a label (the label itself holds the shaped text).
[AddComponentMenu("")]
public sealed class UITextState : MonoBehaviour
{
    [System.NonSerialized] public string shown;
}
