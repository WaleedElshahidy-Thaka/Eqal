using System;
using System.Collections;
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
//   match starting       -> the arena loads behind the start fade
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

    [Tooltip("The arena every match uses until map voting exists (FD-12 Phase C replaces this).")]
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

    // Phase B: always the default. Phase C (FD-12 M3) decides from the players' picks.
    public int ArenaForNewMatch => arenas.Length == 0 ? -1 : Mathf.Clamp(defaultArena, 0, arenas.Length - 1);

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
            var load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (load == null)
            {
                Debug.LogError($"[ArenaManager] Can't load arena scene '{sceneName}' - is it in Build Settings?");
            }
            else
            {
                yield return load;
                var scene = SceneManager.GetSceneByName(sceneName);
                loadedEnvironment = FindInScene<ArenaEnvironment>(scene);
                LoadedArena = target;
                Debug.Log($"[ArenaManager] Arena '{arenas[target].id}' loaded ({sceneName}).");
            }
        }

        busy = false;
    }

    // The lobby stage stays up (as ground for the parked cars, behind the black start fade) until the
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
