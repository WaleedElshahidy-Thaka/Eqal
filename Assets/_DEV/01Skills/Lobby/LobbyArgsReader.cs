using UnityEngine;

// Hands what 01 Skills sent (read once by GameLaunch, before the first scene) to the shared static stores
// the game already uses, before any other script's Awake. Put it on one object in the first scene (Game-Arena).
//
// The editorDebug* fields are used ONLY in the Editor, and only when the argument is missing, so a
// build never falls back to Inspector values. Never save a real token in editorDebugToken - type it
// in during Play Mode testing only. ("admin-local" is the launcher team's offline admin account.)
//
// Runs at -300: before ArabicRect (-200) and RtlMirror (-100), so a test language is in place before any
// screen is laid out or mirrored.
[DefaultExecutionOrder(-300)]
public class LobbyArgsReader : MonoBehaviour
{
    public enum EditorLanguage { NotSent, English, Arabic }

    [Header("Editor Testing (used only in the Editor when the argument is missing)")]
    [Tooltip("--token=. Empty = guest, admin-local = admin. Do NOT save a real token in the scene.")]
    [SerializeField] string editorDebugToken;
    [Tooltip("--bot=. Robot name exactly as in BotSkinLibrary (Gravy, RN, Spark, Core, Cyclone, Bolt).")]
    [SerializeField] string editorDebugBot;
    [Tooltip("--skin=. Skin name as listed for that robot in BotSkinLibrary (e.g. 1..6).")]
    [SerializeField] string editorDebugSkin;
    [Tooltip("--playerName=. Ignored for a guest (shown as Guest).")]
    [SerializeField] string editorDebugPlayerName;
    [Tooltip("--level=. 0 = unknown.")]
    [SerializeField, Min(0)] int editorDebugLevel;
    [Tooltip("--lobbyPath=. Lobby .exe to relaunch on Return to Lobby.")]
    [SerializeField] string editorDebugLobbyPath;
    [Tooltip("--lang=. Not Sent = as 01 Skills sends nothing (English, unless Localization Kit's Test In Arabic is on). " +
             "English / Arabic = as if 01 Skills sent --lang=en / --lang=ar. In the Editor, Arabic shows even while " +
             "Arabic Ready is off in LocalizationKitSettings; a build still needs Arabic Ready.")]
    [SerializeField] EditorLanguage editorDebugLang = EditorLanguage.NotSent;

    void Awake()
    {
#if UNITY_EDITOR && !EQAL_AS_PACKAGE
        string lang = !Missing("lang") || editorDebugLang == EditorLanguage.NotSent ? null
                    : editorDebugLang == EditorLanguage.Arabic ? "ar" : "en";
        GameLaunch.EditorOverride(
            Missing("token") ? editorDebugToken : null,
            Missing("bot") ? editorDebugBot : null,
            Missing("skin") ? editorDebugSkin : null,
            Missing("playerName") ? editorDebugPlayerName : null,
            Missing("level") ? editorDebugLevel : 0,
            Missing("lobbyPath") ? editorDebugLobbyPath : null,
            lang);
        // The kit read --lang before the scene loaded; switch it to the test language now, before any screen
        // is laid out (this runs first). Labels and mirrors also follow GameLanguage.Changed.
        if (lang != null) ZeroOne.LocalizationKit.GameLanguage.Set(lang == "ar");
#endif

        AuthTokenStore.Instance.Token = GameLaunch.Token;

        DataTransferHandler.selectedBotName = GameLaunch.Bot;
        DataTransferHandler.selectedSkinName = GameLaunch.Skin;
        DataTransferHandler.playerName = GameLaunch.PlayerName;
        DataTransferHandler.playerLevel = GameLaunch.Level;

        // Needed to hand control back to 01 Skills (LobbyReturn).
        DataTransferHandler.lobbyPath = GameLaunch.LobbyPath;
        DataTransferHandler.gamesManifestPath = GameLaunch.GamesManifest;

        // The networked display name everyone sees (seats, scoreboard, results) comes from PlayerIdentity.
        PlayerIdentity.SetLocalDisplayName(GameLaunch.PlayerName);

        string account = GameLaunch.IsGuest ? "guest" : GameLaunch.IsAdmin ? "admin" : "account";
        Debug.Log($"[LobbyArgsReader] {account} bot='{GameLaunch.Bot}' skin='{GameLaunch.Skin}' name='{GameLaunch.PlayerName}' " +
                  $"level={GameLaunch.Level} lang={GameLaunch.Language} volume={(GameLaunch.HasVolume ? GameLaunch.Volume.ToString("0.##") : "-")} " +
                  $"lobbyPath='{GameLaunch.LobbyPath}'");
    }

#if UNITY_EDITOR
    static bool Missing(string key) => LaunchArgs.Get(key) == null;
#endif
}
