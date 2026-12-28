// What 01 Skills started Glow Tag with. Read once, before the first scene. Part of the Glow Tag kit (2026-11-26).
//
// Use anywhere:  GameLaunch.PlayerName, GameLaunch.Level, GameLaunch.Bot, GameLaunch.Skin, GameLaunch.IsGuest,
//                GameLaunch.CanPlayOnline, GameLaunch.HasAccount, GameLaunch.Token, GameLaunch.ReturnToLobby()
//
// The five other files of the kit (LaunchArgs, ProcessLauncher, AppHandoff, HandoffReadySignaller, HandoffRunner) are
// the contract with 01 Skills: copy them as they are and never edit them. This file is yours to adapt.
//
// Glow Tag adaptations (marked ADAPTED):
//   - ReturnToLobby() goes through LobbyReturn, which quotes --bot / --skin so a name with spaces survives.
//   - HasVolume: true when 01 Skills sent --volume (GameAudioSettings lets it win at each start).
//   - EditorOverride(): Editor-only test values (LobbyArgsReader's debug fields) act as if 01 Skills had sent them.
//   - ReadFromHost(): inside the ZER01 Android app the values come from EqalGame.Enter, and ReturnToLobby() ends in
//     EqalGame.Exit().
//   - IsLeaving: set by ReturnToLobby(), so the window-close hook (WindowCloseToLobby) lets the final quit through.
using System.Globalization;
using Thaka.Eqal;
using UnityEngine;

public static class GameLaunch
{
    /// <summary>The token of our offline admin account. The server does not know it: never send it.</summary>
    public const string AdminToken = "admin-local";

    /// <summary>The player's token. Empty for a guest.</summary>
    public static string Token { get; private set; } = "";
    /// <summary>The backend game-config name: "GlowTag".</summary>
    public static string Config { get; private set; } = "GlowTag";
    /// <summary>01 Skills' exe, to go back to.</summary>
    public static string LobbyPath { get; private set; } = "";
    /// <summary>Handed back to 01 Skills unchanged, so it still knows which games are installed.</summary>
    public static string GamesManifest { get; private set; } = "";
    /// <summary>Gravy, RN, Spark, Core, Cyclone or Bolt.</summary>
    public static string Bot { get; private set; } = "Gravy";
    /// <summary>The skin name, or empty for the robot's default look.</summary>
    public static string Skin { get; private set; } = "";
    /// <summary>"en" or "ar".</summary>
    public static string Language { get; private set; } = "en";
    /// <summary>The name to show. "Guest" for a guest.</summary>
    public static string PlayerName { get; private set; } = "Guest";
    /// <summary>The player's level in 01 Skills. 0 = not known (a guest, or an older 01 Skills).</summary>
    public static int Level { get; private set; }
    /// <summary>Auto, VeryLow, Low, Medium or High, or empty when 01 Skills sent none. Applied by GameLaunchGraphics.cs.</summary>
    public static string Graphics { get; private set; } = "";
    /// <summary>Master volume, 0 to 1. Already applied to AudioListener.volume.</summary>
    public static float Volume { get; private set; } = 1f;
    /// <summary>ADAPTED: true when 01 Skills sent --volume.</summary>
    public static bool HasVolume { get; private set; }
    /// <summary>ADAPTED: true once ReturnToLobby() has started; the quit that follows must not be stopped.</summary>
    public static bool IsLeaving { get; private set; }

    /// <summary>No account: bots only, no network, no account call, no score sent.</summary>
    public static bool IsGuest => string.IsNullOrEmpty(Token);
    /// <summary>Our team's offline account: everything open, no account call.</summary>
    public static bool IsAdmin => Token == AdminToken;
    /// <summary>The server knows this player: /games calls are allowed.</summary>
    public static bool HasAccount => !IsGuest && !IsAdmin;
    /// <summary>Online matches are offered. A guest gets "Start with bots" only.</summary>
    public static bool CanPlayOnline => !IsGuest;

    static string rawPlayerName = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Read()
    {
        if (EqalGame.Hosted) return;
        IsLeaving = false;
        Token = ZeroOne.Interop.GameTokenHandoff.Take(LaunchArgs.Get(ZeroOne.Interop.GameTokenHandoff.ArgKey, ""));
        Config = LaunchArgs.Get("config", Config);
        LobbyPath = LaunchArgs.Get("lobbyPath", "");
        GamesManifest = LaunchArgs.Get("gamesManifest", "");
        Bot = LaunchArgs.Get("bot", Bot);
        Skin = LaunchArgs.Get("skin", "");
        Language = LaunchArgs.Get("lang", "en").ToLowerInvariant() == "ar" ? "ar" : "en";
        Graphics = LaunchArgs.Get("graphics", "");

        rawPlayerName = LaunchArgs.Get("playerName", "").Trim();
        UpdatePlayerName();
        Level = int.TryParse(LaunchArgs.Get("level", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out int level) && level > 0 ? level : 0;

        HasVolume = float.TryParse(LaunchArgs.Get("volume", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out float v);
        if (HasVolume) Volume = Mathf.Clamp01(v);
        AudioListener.volume = Volume;

#if UNITY_STANDALONE && !UNITY_EDITOR
        // Opened from its own folder, not from 01 Skills. Desktop only: mobile builds have no 01 Skills launcher
        // and start as a guest.
        if (string.IsNullOrEmpty(LobbyPath)) { Debug.LogWarning("[GameLaunch] Open Glow Tag from 01 Skills."); Application.Quit(); }
#endif
    }

    /// <summary>ADAPTED: inside the ZER01 Android app, the same values straight from the app.</summary>
    internal static void ReadFromHost(EqalSession session)
    {
        ResetToDefaults();
        Token = session.token ?? "";
        if (!string.IsNullOrEmpty(session.configName)) Config = session.configName;
        if (!string.IsNullOrEmpty(session.bot)) Bot = session.bot;
        Skin = session.skin ?? "";
        Language = session.language == "ar" ? "ar" : "en";
        rawPlayerName = (session.playerName ?? "").Trim();
        UpdatePlayerName();
        Level = Mathf.Max(0, session.level);
        HasVolume = session.hasVolume;
        if (HasVolume) Volume = Mathf.Clamp01(session.volume);
        AudioListener.volume = Volume;
    }

    internal static void ResetToDefaults()
    {
        IsLeaving = false;
        Token = LobbyPath = GamesManifest = Skin = Graphics = rawPlayerName = "";
        Config = "GlowTag";
        Bot = "Gravy";
        Language = "en";
        Level = 0;
        HasVolume = false;
        Volume = 1f;
        UpdatePlayerName();
    }

    static void UpdatePlayerName() => PlayerName = IsGuest || rawPlayerName.Length == 0 ? "Guest" : rawPlayerName;

#if UNITY_EDITOR
    /// <summary>ADAPTED, Editor only: test values used as if 01 Skills had sent them. Null or empty = keep what arrived.</summary>
    public static void EditorOverride(string token, string bot, string skin, string playerName, int level, string lobbyPath,
                                      string language = null)
    {
        if (!string.IsNullOrEmpty(language)) Language = language == "ar" ? "ar" : "en";
        if (!string.IsNullOrEmpty(token)) Token = token;
        if (!string.IsNullOrEmpty(bot)) Bot = bot;
        if (!string.IsNullOrEmpty(skin)) Skin = skin;
        if (!string.IsNullOrWhiteSpace(playerName)) rawPlayerName = playerName.Trim();
        if (level > 0) Level = level;
        if (!string.IsNullOrEmpty(lobbyPath)) LobbyPath = lobbyPath;
        UpdatePlayerName();
    }
#endif

    /// <summary>The one way out: every exit button (pause menu, game over, window close) calls this.
    /// ADAPTED: returns true when 01 Skills was started (Glow Tag quits once it has drawn), false when it could not be
    /// started and Glow Tag quits right away.</summary>
    public static bool ReturnToLobby()
    {
        if (EqalGame.Entered) { EqalGame.Exit(); return true; }
        if (IsLeaving) return true; // already on the way out (a second button press, or the window closing meanwhile)
        IsLeaving = true;
        Time.timeScale = 1;
        // ADAPTED: LobbyReturn sends --launcher=false --bot --skin --gamesManifest (quoted, no token) and calls
        // AppHandoff.SwitchTo, which keeps Glow Tag on screen until 01 Skills has drawn its first frame.
        if (LobbyReturn.TrySwitch()) return true;
        AppHandoff.Quit();
        return false;
    }
}
