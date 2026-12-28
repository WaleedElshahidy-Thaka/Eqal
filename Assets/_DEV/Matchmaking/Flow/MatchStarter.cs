
using System.Collections.Generic;
using Fusion;
using Fusion.Addons.Physics;
using UnityEngine;

public static class MatchStarter
{
    // How long the host waits for slow machines to load the arena before starting without them.
    // Their cars are already in place; they just see the arena late.
    const float ArenaLoadTimeoutSeconds = 15f;

    static NetworkRunner begunFor;        // the runner this match was started on (once per runner)
    static NetworkRunner waitingFor;      // the runner the arena wait below belongs to
    static float waitingSince;

    // Called every frame on every machine once the session says the match is starting. Only the host
    // acts, and only once: when its own arena is loaded and every player has reported theirs (or the
    // timeout passed), it moves all cars onto the arena's start spots and starts the match.
    public static void TryBeginMatch(NetworkRunner runner, int realPlayerCount, int botCount)
    {
        if (runner == null || !runner.IsRunning || !HasAuthority(runner)) return;
        if (begunFor == runner) return;

        // Already running - including a match restored after a host migration.
        if (CrownMatchState.Instance != null) { begunFor = runner; return; }

        var session = MatchmakingSessionState.Local;
        if (session == null || session.Halted) return;

        // No ArenaManager = an old all-in-one scene with its arena built in: start at once, as before.
        var arenas = ArenaManager.Instance;
        if (arenas != null)
        {
            int arena = session.ArenaIndex - 1;
            if (!arenas.IsLoaded(arena)) return;

            if (waitingFor != runner) { waitingFor = runner; waitingSince = Time.unscaledTime; }
            bool timedOut = Time.unscaledTime - waitingSince >= ArenaLoadTimeoutSeconds;
            if (!EveryPlayerHasArena(session.ArenaIndex) && !timedOut) return;
            if (timedOut) Debug.LogWarning("[Match] Not every player loaded the arena in time - starting anyway.");

            PlaceCarsAtStart();
        }

        begunFor = runner;
        StartMatch(runner, realPlayerCount, botCount);
    }

    static bool HasAuthority(NetworkRunner runner) =>
        runner.GameMode == GameMode.Shared ? runner.IsSharedModeMasterClient : runner.IsServer;

    static bool EveryPlayerHasArena(int arenaIndex)
    {
        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player == null || !player.HasState || player.IsBot) continue;
            if (player.LoadedArena != arenaIndex) return false;
        }
        return true;
    }

    // Host only. Cars waited in the lobby's parking spots; move each onto its seat's start spot in the
    // arena (StartAnchors of the loaded arena), standing still.
    static void PlaceCarsAtStart()
    {
        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player == null || !player.HasState) continue;

            Vector3 position = LobbyLayout.SlotPosition(player.Slot);
            Quaternion rotation = LobbyLayout.SlotRotation(player.Slot);

            var body = player.GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            var networkBody = player.GetComponent<NetworkRigidbody>();
            if (networkBody != null) networkBody.Teleport(position, rotation);
            else player.transform.SetPositionAndRotation(position, rotation);
        }
        Physics.SyncTransforms();
        Debug.Log($"[Match] {players.Count} car(s) placed on the arena's start spots.");
    }

    public static void StartMatch(
        NetworkRunner runner,
        int realPlayerCount,
        int botCount)
    {
        if (runner == null || !runner.IsRunning)
            return;

        Debug.Log(
            $"[Matchmaking] Starting match: {realPlayerCount} player(s), " +
            $"{botCount} bot(s).");

        // Only the server/host may spawn the shared match state.
        bool hasAuthority = runner.GameMode == GameMode.Shared
                            ? runner.IsSharedModeMasterClient
                            : runner.IsServer;

        if (!hasAuthority)
            return;

        // Prevent spawning another match state if one already exists.
        if (CrownMatchState.Instance != null)
            return;

        NetworkObject prefab =
            GameAssets.Prefab("CrownMatchState");

        if (prefab == null)
        {
            Debug.LogError(
                "[Match] CrownMatchState.prefab not found (GameAssets, Resources).");
            return;
        }

        List<PlayerMatchState> players =
            new List<PlayerMatchState>(PlayerRoster.Active);

        var eligibleCars = new List<NetworkObject>();

        foreach (PlayerMatchState player in players)
        {
            if (player == null || player.Object == null)
                continue;

            if (!player.IsBot)
                eligibleCars.Add(player.Object);
        }

        if (eligibleCars.Count == 0)
        {
            Debug.LogError(
                "[Match] No eligible player cars found. " +
                "Check that PlayerRoster is populated before StartMatch.");
            return;
        }

        NetworkObject matchObject = runner.Spawn(prefab);

        if (matchObject == null)
        {
            Debug.LogError("[Match] Failed to spawn match state.");
            return;
        }

        CrownMatchState crown =
            matchObject.GetComponent<CrownMatchState>();

        MatchTimerState timer =
            matchObject.GetComponent<MatchTimerState>();

        if (crown == null || timer == null)
        {
            Debug.LogError(
                "[Match] CrownMatchState prefab must contain both " +
                "CrownMatchState and MatchTimerState.");

            runner.Despawn(matchObject);
            return;
        }
       
        bool flowControl = HandleCrownSpawning(runner, matchObject, crown);
        if (!flowControl)
        {
            return;
        }

        HandleCrateSpawning(runner);
        
    }

    private static void HandleCrateSpawning(NetworkRunner runner)
    {
        PowerUpCrateSpawner crateSpawner = Object.FindFirstObjectByType<PowerUpCrateSpawner>();

        if (crateSpawner == null)
        {
            Debug.LogError(
                "[Match] PowerUpCrateSpawner is missing from the match scene.");
            return ;
        }

        if (!crateSpawner.SpawnForMatch(runner))
        {
            Debug.LogError(
                "[Match] Power-up crate spawning failed.");
            return ;
        }

        return ;
    }

    private static bool HandleCrownSpawning(NetworkRunner runner, NetworkObject matchObject, CrownMatchState crown)
    {
        CrownSpawnManager crownSpawner =
               Object.FindFirstObjectByType<CrownSpawnManager>();

        if (crownSpawner == null)
        {
            Debug.LogError(
                "[Match] CrownSpawnManager is missing from the match scene.");
            runner.Despawn(matchObject);
            return false;
        }

        if (!crownSpawner.SpawnCrown(runner, crown))
        {
            Debug.LogError("[Match] Crown spawning failed.");
            runner.Despawn(matchObject);
            return false;
        }
        Debug.Log("[Match] Crown and timer initialized.");
        return true;
    }

    // Keep this only if another part of your project still calls it.
    // It does not initialize a networked match.
    public static void StartMatch(int realPlayerCount, int botCount)
    {
        Debug.LogWarning(
            "[Match] The non-networked StartMatch overload was called. " +
            "Use StartMatch(NetworkRunner, int, int) instead.");
    }
}
