using System;
using System.Collections;
using UnityEngine;
using ZeroOne.LocalizationKit;
using Object = UnityEngine.Object;

namespace Thaka.Eqal
{
    // How a host (the ZER01 Android app) opens and closes EQAL inside its own process:
    //
    //   EqalGame.Enter(session, host, onExit);
    //   host loads EqalGame.SceneAddress(EqalGame.BaseScene)
    //   ... the player plays; arenas are asked from the host (IEqalHost.LoadArena). Every way back to 01 Skills
    //   (GameLaunch.ReturnToLobby) calls EqalGame.Exit(), which cleans up and runs onExit.
    //   The host then loads its own scene again.
    //
    // The host has paid /games/start for the first match, as the desktop lobby does; MatchEnergyGate pays for every
    // match after it. A session with no token is a guest: bots only, no network, no server calls.
    //
    // On Windows and Mac none of this runs: GameLaunch reads the command line 01 Skills started the game with.
    public static class EqalGame
    {
        // The package's version (EqalPackageBuilder writes it into package.json).
        public const string Version = "1.1.0";

        // The Addressables group, which the app turns into the game's Play asset pack (letters, digits, underscores).
        public const string GroupName = "Eqal";

        public const string BaseScene = "Game-Base";

        // Every scene of the game, by file name: the build list's enabled scenes (EqalPackageBuilder compares the two).
        public static readonly string[] SceneNames = { BaseScene, "Arena-SunkenCourt", "Arena-Bazaar", "Arena-AarifOasis" };

        public static string SceneAddress(string sceneName) => GroupName + "/" + sceneName;

        /// <summary>True in a project that has EQAL installed as a package: it never starts by itself there.</summary>
        public static bool Hosted
        {
            get
            {
#if EQAL_AS_PACKAGE
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>Between Enter and Exit.</summary>
        public static bool Entered { get; private set; }

        /// <summary>The session the host handed in; null when not entered.</summary>
        public static EqalSession Session { get; private set; }

        static IEqalHost host;
        static Action<EqalExit> exitToHost;
        static float volumeBefore;
        static int sleepBefore;

        /// <summary>Called by the host before it loads the base scene. onExit runs once the player has left the game.</summary>
        public static void Enter(EqalSession session, IEqalHost arenaHost, Action<EqalExit> onExit)
        {
            if (Entered)
            {
                Debug.LogWarning("[EQAL] Enter was called while the game is already entered; ignored.");
                return;
            }

            Entered = true;
            Session = session ?? new EqalSession();
            host = arenaHost ?? throw new ArgumentNullException(nameof(arenaHost));
            exitToHost = onExit;

            volumeBefore = AudioListener.volume;
            sleepBefore = Screen.sleepTimeout;
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // waiting for players: a sleeping phone drops out

            ResetStatics();
            MatchmakingFlowController.BeforeSearch = null;
            GameLaunch.ReadFromHost(Session);
            GameLanguage.Set(GameLaunch.Language == GameLanguage.Arabic);
        }

        /// <summary>Every way out ends here. Leaves nothing behind, because the process lives on after the game.</summary>
        public static void Exit(EqalExit reason = EqalExit.Closed)
        {
            if (!Entered)
            {
                Debug.LogWarning("[EQAL] Exit was called while the game is not entered; ignored.");
                return;
            }
            Entered = false;

            // The screen stays up until the host's own scene has loaded: no new search may start meanwhile.
            MatchmakingFlowController.BeforeSearch = _ => { };
            MatchmakingServices.QuickMatch.CancelQuickMatch();
            var flow = Object.FindFirstObjectByType<MatchmakingFlowController>();
            if (flow != null) flow.LeaveMatch();
            FrozenWorld.Clear();
            if (CursorManager.Instance != null) Object.Destroy(CursorManager.Instance.gameObject);

            ResetStatics();
            GameLaunch.ResetToDefaults();
            AudioListener.volume = volumeBefore;
            Screen.sleepTimeout = sleepBefore;
            Session = null;
            host = null;

            var exit = exitToHost;
            exitToHost = null;
            exit?.Invoke(reason);
        }

        /// <summary>Loads an arena on top of the base scene through the host; loaded says whether it worked.</summary>
        internal static IEnumerator LoadArena(string sceneName, Action<bool> loaded)
        {
            IArenaLoad load = host?.LoadArena(sceneName);
            while (load != null && !load.IsDone) yield return null;
            loaded(load != null && !load.Failed);
        }

        static void ResetStatics()
        {
            Time.timeScale = 1f;
            AuthTokenStore.Instance.Clear();
            PlayerDataStore.Instance.Clear();
            DataTransferHandler.ResetToDefaults();
            PlayerIdentity.SetLocalDisplayName(null);
            PlayerInfoUI.ResetStatics();
            UserProgressSync.ResetStatics();
            GameAudioSettings.ResetStatics();
            BotBrain.ResetStatics();
            SeatPalette.ResetStatics();
            OilSurfaceRegistry.ResetStatics();
        }
    }

    /// <summary>Why the game handed control back.</summary>
    public enum EqalExit
    {
        /// <summary>The player left, or could not pay for another match.</summary>
        Closed,
        /// <summary>The server refused the session: the host asks the player to sign in again.</summary>
        SignInAgain,
    }

    /// <summary>What the host hands the game on Enter.</summary>
    [Serializable]
    public class EqalSession
    {
        public string token = "";             // empty = guest
        public string apiBase = "";           // e.g. https://dev.01skills.com/api/v2; empty = GameService.DefaultBaseUrl
        public string configName = "GlowTag"; // the game's name on the server
        public string bot = "Gravy";          // Gravy, RN, Spark, Core, Cyclone or Bolt
        public string skin = "";              // empty = the robot's default look
        public string playerName = "";        // shown to the other players
        public int level;                     // 0 = unknown
        public string language = "en";        // "en" / "ar"
        public bool hasVolume;
        public float volume = 1f;             // 0..1
    }

    /// <summary>What EQAL needs from the app it runs inside.</summary>
    public interface IEqalHost
    {
        /// <summary>Starts loading an arena scene on top of the scenes already open. EQAL unloads it itself.</summary>
        IArenaLoad LoadArena(string sceneName);
    }

    /// <summary>An arena load in progress, however the scene is stored.</summary>
    public interface IArenaLoad
    {
        bool IsDone { get; }
        bool Failed { get; }
    }
}
