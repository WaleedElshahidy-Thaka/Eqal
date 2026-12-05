# 01 Localization Kit (Arabic)

English + Arabic for any Unity 6 game, built from the Arabic work in 01 Skills. Install it, run two menu items,
write your sheet, and put components on your screens. No code from 01 Skills or the launcher is needed.

What it does:

| | |
|---|---|
| **Language** | Read from `--lang=en` / `--lang=ar` before the first scene, whoever starts the game (01 Launcher, 01 Skills). Stays English until you turn **Arabic Ready** on. |
| **Translation sheet** | One CSV: `textID,English,Arabic,Status,Context,Notes`. Excel error cells (`#NAME?`) never reach the screen. |
| **Arabic text** | Joined letters, right to left, correct line order, Latin words and numbers in the right order, on normal TextMeshPro labels. |
| **Arabic digits** | Values (`{0}`) show as ٠١٢٣٤٥٦٧٨٩ in Arabic; digits written in the text (`WRO 2026`) stay. |
| **Mirroring** | One component per screen flips positions, layout groups, alignment, sliders and fills. Art is not flipped. |
| **Images** | Optional: art with words in it swaps to its `_AR` version. Text-free art + a label is better. |
| **Server text** | `ServerText.Pick(title, title_ar)`: Arabic, or English when the Arabic is empty. |
| **Editor tools** | Project setup, font setup, Arabic test switch, Check Sheet, Link Labels, Connect Arabic Images. |

Needs Unity 6000.0 or newer (TextMeshPro inside `com.unity.ugui` 2.0).

## Install

Pick one. All three give the same package.

- **Git (recommended once the repo exists):** Window → Package Manager → **+** → *Add package from git URL* →
  `https://github.com/<your-org>/ZeroOne-LocalizationKit.git#v1.0.0`. Updating = changing the tag.
  Every PC needs Git installed and access to the repo.
- **Folder:** Package Manager → **+** → *Add package from disk* → this folder's `package.json`.
- **Embedded:** copy this folder into the project's `Packages/` folder.

## Set up (once per game)

1. **Tools → Localization Kit → Set Up Project.** Creates `Assets/LocalizationKit/Resources/LocalizationKitSettings`
   and a starter `Assets/LocalizationKit/GameLocalization.csv`. **Arabic Ready** is off.
2. **Tools → Localization Kit → Set Up Arabic Fonts.** Copies Tajawal and Noto Sans Arabic into
   `Assets/LocalizationKit/Fonts`, makes dynamic TMP font assets, and adds Tajawal to TMP Settings' fallback list, so
   every label can show Arabic without changing its font. (Needs TMP Essential Resources imported.)
3. Fill the sheet: **English** and **Context** for every key; leave **Arabic** empty and send it to the translator.
4. Put components on your screens (below), test with **Tools → Localization Kit → Test In Arabic (Editor)**.
5. When the checklist at the end passes, turn **Arabic Ready** on in `LocalizationKitSettings`.

## Use

**Scene labels:** add **Localized Label** to the TMP object and type its `textID`. Or select a screen and run
**Tools → Localization Kit → Link Labels In Selection**: every label whose text matches exactly one English cell gets
its key. Review the Console list.

**Labels set from code:**

```csharp
using ZeroOne.LocalizationKit;

title.ShowLocalized("menu_play");                                    // a key
score.ShowLocalized("results_score", points);                         // {0} = points; Arabic digits in Arabic
news.ShowLocalized(() => ServerText.Pick(item.title, item.title_ar)); // server text, redrawn on a language change
playerName.ShowLocalized(() => player.Name);                          // Arabic names are joined in both languages

string text = Loc.Get("menu_play");                                   // just the string
bool arabic = GameLanguage.IsArabic;                                  // ask the language
GameLanguage.Changed += Redraw;                                       // if you draw text yourself
ArabicText.Set(label, anyText);                                       // one-off text, not redrawn
```

Never type Arabic into a label in the Inspector, never write Arabic in code, and never add RTLTMPro's
`RTLTextMeshPro` component: text shaped twice comes out backwards.

**Screens:** add **RTL Mirror** to each screen root. Exceptions: **Keep Left To Right** (*Children*: the element moves,
its insides don't; *Everything*: nothing moves). Arrows and back icons: **Flip In RTL**. A script that lays out UI in
`Awake` needs `[DefaultExecutionOrder(RtlMirror.ExecutionOrder - 100)]`. Code that moves UI to fixed x positions must
negate them when `GameLanguage.IsArabic`.

**Images with words (only if they can't be text-free):** save the Arabic version anywhere under `Assets` as
`<sprite name>_AR.png`, on the same canvas size and position as the English one, then run
**Tools → Localization Kit → Connect Arabic Images**. It copies the import settings and adds **Localized Image** to
every UI Image showing the English sprite, in prefabs and enabled build scenes. Safe to run again.

**Multiplayer:** each player sees their own language. Send keys, numbers and raw names over the network, never
translated or shaped text.

**Typing fields:** don't shape `TMP_InputField` text in place (the caret breaks). Emails, passwords and codes stay
left-to-right.

## Check

- **Tools → Localization Kit → Check Sheet:** duplicate keys, empty English, keys not lower_snake_case, `{0}` that
  differ between English and Arabic, Excel error cells, and the list of keys without Arabic.
- **Tests:** add the package to the project's `manifest.json` `"testables": ["com.zeroone.localizationkit"]`, then
  Window → General → Test Runner → EditMode.

## Done when

- [ ] `--lang=ar`: the first screen is already Arabic and mirrored. `--lang=en` and no argument: identical to before
- [ ] Every screen: letters joined, lines in order, no English left except Latin names (01 Skills, WRO, Python, robot
  names, codes, emails)
- [ ] Values, scores, timers in Arabic digits; `WRO 2026`, `EV3` unchanged
- [ ] Mirrored correctly; art not mirrored (directional icons use Flip In RTL)
- [ ] No label cut off (auto-size with a minimum; send overflow to the designer)
- [ ] Images with words: Arabic version in place, or the art made text-free
- [ ] Server text in Arabic, English where `_ar` is empty
- [ ] Check Sheet: 0 errors; EditMode tests pass
- [ ] A real build started by the launcher or 01 Skills, in both languages
- [ ] Then turn **Arabic Ready** on

## Problems

| You see | Fix |
|---|---|
| Letters separate, or the word backwards | Remove any `RTLTextMeshPro` component or manual reverse; use the kit only |
| Boxes instead of letters | Run Set Up Arabic Fonts; the label's font needs Tajawal as fallback |
| Arabic sits higher than English | Copy the English font asset's Face Info line metrics to the Tajawal asset |
| `#NAME?` in the sheet | The translator types `'+ 60 CHIPS` (apostrophe first) |
| A label stays English after a switch | Set it with `ShowLocalized` or a Localized Label, not `label.text =` |
| First screen English, the rest Arabic | Don't set the language in an `Awake`; the kit already reads it before the first scene |
| Arabic name scrambled for other players | Send the raw name, not shaped text |

## Inside

| Folder | |
|---|---|
| `Runtime/Language` | `GameLanguage`, `CommandLine` |
| `Runtime/Strings` | `Loc`, `StringTable`, `CsvReader`, `ArabicNumbers`, `ServerText` |
| `Runtime/Text` | `ArabicText`, `LocalizedLabel`, the shaper, `Rtl/` (RTLTMPro 4.0.0 shaping core, MIT) |
| `Runtime/Layout` | `RtlMirror`, `KeepLeftToRight`, `FlipInRtl` |
| `Runtime/Images` | `LocalizedImage` |
| `Editor` | The Tools → Localization Kit menu |
| `Tests/Editor` | EditMode tests |
| `Fonts~` | Tajawal, Noto Sans Arabic (SIL OFL), copied into the project by Set Up Arabic Fonts |
| `Samples~/Starter` | An example sheet (Package Manager → this package → Samples) |

Third-party licences: see `Third Party Notices.md`.
