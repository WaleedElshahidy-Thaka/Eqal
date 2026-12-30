using System;
using System.Collections;
using Thaka.Eqal;
using UnityEngine;
using UnityEngine.SceneManagement;

// Loads the match's arena on top of the base scene, on every machine, and unloads it afterwards.
// Lives in the base scene (the scene with the UI, matchmaking and lobby stage).
//
// Each machine loads the arena itself, from the host's choice in MatchmakingSessionState.ArenaIndex -
// no networked scene loading. The arenas hold no networked objects, so nothing has to be synchronised
// beyond that number. Once the arena is in, this machine's car reports it (PlayerMatchState.LoadedArena)
// and the host starts the match when every player has it (MatchStarter.TryBeginMatch).
//
//   lobby                -> no arena; the lobby stage (bazaar plateau) is shown
//   match starting       -> the arena loads while the lobby is still on screen
//   match running        -> lobby stage hidden, the arena's sky/ambient/fog applied
//   results / reconnect  -> the arena stays
//   back to the lobby    -> the arena is unloaded, the lobby stage and its lighting come back
public class ArenaManager : MonoBehaviour
{
    [Serializable]
    public class ArenaEntry
    {
        [Tooltip("Stable id, e.g. map_sunken_court. FD-12's MapDefinition.MapID.")]
        public string id;
        [Tooltip("Scene name as in Build Settings. The scene must be in the build.")]
        public string sceneName;
    }

    [Tooltip("Every playable arena. The index in this list is what the host sends to the other players, " +
             "so only append - never reorder or remove.")]
    [SerializeField] ArenaEntry[] arenas = new ArenaEntry[0];

    [Tooltip("Played when no seated player sent map picks (e.g. a test client). Otherwise the players' " +
             "picks decide (FD-12 §3, ChooseArenaForMatch).")]
    [SerializeField, Min(0)] int defaultArena;

    [Tooltip("The lobby's set (art, lights, volumes). Hidden while an arena is in use.")]
    [SerializeField] GameObject lobbyStage;

    [Tooltip("The lobby's sky/ambient/fog, captured in the editor (right-click > Capture From This Scene with " +
             "the base scene open). Put back when the arena goes. Empty = captured when the game starts, " +
             "which can pick up a low quality preset's cuts (fog off).")]
    [SerializeField] ArenaEnvironment lobbyEnvironmentSource;

    [SerializeField] MatchmakingFlowController flow;

    public static ArenaManager Instance { get; private set; }

    // Index of the arena currently loaded, -1 = none.
    public int LoadedArena { get; private set; } = -1;
    public int Count => arenas.Length;
    public bool Busy => busy;

    public int DefaultArena => arenas.Length == 0 ? -1 : Mathf.Clamp(defaultArena, 0, arenas.Length - 1);

    // FD-12 §3, host only, once at TriggerStart: the map most players picked.
    //   - only real players still searching count (bots never; a late joiner isn't searching)
    //   - a tie, everyone picking the same maps, or a solo player: random among the leaders
    //   - nobody sent picks: the default arena
    public int ChooseArenaForMatch()
    {
        var picks = new System.Collections.Generic.List<int>();
        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (p == null || !p.HasState || p.IsBot || !p.IsSearching) continue;
            picks.Add(p.MapPicks);
        }
        return MostPicked(picks, arenas.Length, DefaultArena, UnityEngine.Random.Range);
    }

    // The count itself: picks = one bitmask per real player (bit i = arena i). Ties are drawn with
    // random(0, leaders). No usable picks at all -> fallback.
    public static int MostPicked(System.Collections.Generic.IList<int> picks, int arenaCount, int fallback,
                                 Func<int, int, int> random)
    {
        if (arenaCount <= 0) return -1;
        int valid = arenaCount >= 31 ? int.MaxValue : (1 << arenaCount) - 1;
        var votes = new int[arenaCount];
        bool anyPicks = false;
        foreach (int raw in picks)
        {
            int mask = raw & valid;
            if (mask == 0) continue;
            anyPicks = true;
            for (int a = 0; a < arenaCount; a++)
                if ((mask & (1 << a)) != 0) votes[a]++;
        }
        if (!anyPicks) return fallback;

        int best = 0, leaders = 0;
        for (int a = 0; a < arenaCount; a++) best = Mathf.Max(best, votes[a]);
        for (int a = 0; a < arenaCount; a++) if (votes[a] == best) leaders++;
        int pick = random(0, leaders);
        for (int a = 0; a < arenaCount; a++)
            if (votes[a] == best && pick-- == 0) return a;
        return fallback;
    }

    public int IndexOf(string id)
    {
        for (int i = 0; i < arenas.Length; i++)
            if (arenas[i].id == id) return i;
        return -1;
    }

    // The match exists and the arena, with its own sky and lighting, has taken over from the lobby stage.
    public bool ArenaInUse => arenaInUse;

    public bool IsLoaded(int index) => !busy && index >= 0 && LoadedArena == index;

    public ArenaEntry Entry(int index) => index >= 0 && index < arenas.Length ? arenas[index] : null;

    bool busy;
    bool arenaInUse;                // lobby stage hidden + arena environment applied
    bool lobbyCollidersOn = true;
    Collider[] lobbyColliders = new Collider[0];
    EnvironmentSettings lobbyEnvironment;
    Light lobbySun;
    ArenaEnvironment loadedEnvironment;
    float lastReportTime = -999f;

    void Awake()
    {
        Instance = this;
        lobbyEnvironment = EnvironmentSettings.Capture();
        lobbySun = RenderSettings.sun;
        if (lobbyStage != null) lobbyColliders = lobbyStage.GetComponentsInChildren<Collider>(true);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        int desired = DesiredArena();
        if (!busy && desired != LoadedArena)
            StartCoroutine(SwitchTo(desired));

        UpdateArenaInUse();
        ReportLoaded();
    }

    int DesiredArena()
    {
        var session = MatchmakingSessionState.Local;
        if (session != null && session.Object != null && session.Object.IsValid && session.MatchStarting)
        {
            int chosen = session.ArenaIndex - 1; // 1-based on the network, 0 = not chosen
            if (chosen >= 0 && chosen < arenas.Length) return chosen;
        }

        // Keep the arena while the match is still on screen: results, or a host hand-over in progress
        // (the session object is gone for a moment then).
        if (LoadedArena >= 0 && flow != null &&
            (flow.IsShowingResults || flow.Phase == MatchmakingPhase.Reconnecting || flow.Phase == MatchmakingPhase.Resuming))
            return LoadedArena;

        return -1;
    }

    IEnumerator SwitchTo(int target)
    {
        busy = true;

        if (LoadedArena >= 0)
        {
            SetArenaInUse(false);
            var old = SceneManager.GetSceneByName(arenas[LoadedArena].sceneName);
            LoadedArena = -1;
            loadedEnvironment = null;
            if (old.IsValid() && old.isLoaded) yield return SceneManager.UnloadSceneAsync(old);
        }

        if (target >= 0)
        {
            string sceneName = arenas[target].sceneName;
            bool loaded = false;
            if (EqalGame.Entered) yield return EqalGame.LoadArena(sceneName, ok => loaded = ok);
            else
            {
                var load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
                yield return load;
                loaded = load != null;
            }
            if (!loaded)
            {
                Debug.LogError($"[ArenaManager] Can't load arena scene '{sceneName}' - is it in Build Settings (or the app's asset pack)?");
                yield return new WaitForSecondsRealtime(1f); // Update asks again
            }
            else
            {
                var scene = SceneManager.GetSceneByName(sceneName);
                loadedEnvironment = FindInScene<ArenaEnvironment>(scene);
                LoadedArena = target;
                MapSelectorUI.MarkPlayed(arenas[target].id); // FD-12 §6: clears the map's NEW badge
                Debug.Log($"[ArenaManager] Arena '{arenas[target].id}' loaded ({sceneName}).");
            }
        }

        busy = false;
    }

    // The lobby stage stays up (it is still on screen while the arena loads) until the
    // host has moved the cars into the arena and the match object exists.
    //
    // The lobby stage's colliders go as soon as an arena is in, though: the arenas and the lobby set
    // share world space (the bazaar terrain covers the Sunken Court area), and the cars must not catch
    // lobby ground when they are moved into the arena. The hidden lobby cars wait on their own pad
    // (LobbyParking), not on the lobby stage, so nothing needs those colliders then.
    void UpdateArenaInUse()
    {
        bool inUse = LoadedArena >= 0 && !busy && (arenaInUse || MatchTimerState.Instance != null);
        if (inUse != arenaInUse) SetArenaInUse(inUse);

        bool collidersOn = LoadedArena < 0 && !busy;
        if (collidersOn != lobbyCollidersOn)
        {
            lobbyCollidersOn = collidersOn;
            foreach (var c in lobbyColliders) if (c != null) c.enabled = collidersOn;
        }
    }

    void SetArenaInUse(bool inUse)
    {
        arenaInUse = inUse;
        if (lobbyStage != null) lobbyStage.SetActive(!inUse);

        if (inUse && loadedEnvironment != null) loadedEnvironment.Apply();
        else if (!inUse && lobbyEnvironmentSource != null) lobbyEnvironmentSource.Apply();
        else if (!inUse) lobbyEnvironment.Apply(lobbySun);

        // The quality preset's cuts (fog off, no skybox, cheap materials) for the newly shown set, now
        // rather than at the next rescan.
        Thaka.Graphics.PresetCuts.Refresh();
    }

    // Tell the host this machine has the arena (resent until the host has it).
    void ReportLoaded()
    {
        var session = MatchmakingSessionState.Local;
        var local = PlayerRoster.Local;
        if (session == null || local == null || !local.HasState || busy) return;
        if (!session.MatchStarting || session.ArenaIndex - 1 != LoadedArena || LoadedArena < 0) return;
        if (local.LoadedArena == session.ArenaIndex) return;
        if (Time.unscaledTime - lastReportTime < 0.5f) return;

        lastReportTime = Time.unscaledTime;
        local.RPC_ReportArenaLoaded(session.ArenaIndex);
    }

    static T FindInScene<T>(Scene scene) where T : Component
    {
        if (!scene.IsValid()) return null;
        foreach (var root in scene.GetRootGameObjects())
        {
            var found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }
}
