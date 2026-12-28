using System;
using System.Collections;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using UnityEngine;

// Real Photon Fusion 2 Quick Match backend. GameMode.AutoHostOrClient: the first searcher becomes
// host, later ones join as clients; players never see the difference. Host/Client (not Shared)
// because car-vs-car contact needs a single authority to resolve it (GDD doc 05).
//
// Host migration: when the host drops, every survivor gets a token, shuts its runner down and
// starts a new one - the elected peer as host restoring the snapshot, the rest reconnecting.
//
// OPEN QUESTION: verify that matchmaking without a SessionName really filters by the GameId
// session property before relying on it to separate two games sharing one App ID.
public class QuickMatchFusionService : IQuickMatchService
{
    const int MigrationAttempts = 5;
    const int MigrationRetryMilliseconds = 1500;
    readonly QuickMatchRunnerFactory runnerFactory;

    NetworkRunner connectingRunner;
    FusionActiveQuickMatchSession activeSession;
    string gameId;

    public event Action HostLost;
    public event Action<IActiveQuickMatchSession> SessionRestored;
    public event Action<string> SessionFailed;

    public QuickMatchFusionService()
    {
        runnerFactory = new QuickMatchRunnerFactory(new PlayerLobbySpawner(),
            (runner, token) => _ = HandleHostMigration(runner, token));
    }

    static bool HasAppId
    {
        get
        {
            var settings = GameAssets.Photon;
            return settings != null && settings.AppSettings != null && !string.IsNullOrEmpty(settings.AppSettings.AppIdFusion);
        }
    }

    public IEnumerator StartQuickMatch(string gameId, Action<StartQuickMatchResult> onResult)
    {
        // A guest plays offline (GameMode.Single): no Photon connection, so no App ID needed.
        bool offline = GameLaunch.IsGuest;
        if (!offline && !HasAppId)
        {
            onResult?.Invoke(StartQuickMatchResult.Fail("Photon Fusion App ID isn't configured yet."));
            yield break;
        }

        this.gameId = gameId;
        var runner = runnerFactory.CreateRunner();
        connectingRunner = runner;

        var args = runnerFactory.BaseArgs(runner, gameId);
        args.GameMode = offline ? GameMode.Single : GameMode.AutoHostOrClient;
        args.IsVisible = true;
        args.IsOpen = true;

        var startTask = runner.StartGame(args);
        while (!startTask.IsCompleted) yield return null;

        bool cancelled = connectingRunner != runner;
        connectingRunner = null;

        if (!startTask.Result.Ok || cancelled || !runner.IsRunning)
        {
            if (runner != null) UnityEngine.Object.Destroy(runner.gameObject);
            onResult?.Invoke(StartQuickMatchResult.Fail(cancelled ? "Cancelled." : $"Could not find or open a match: {startTask.Result.ShutdownReason}"));
            yield break;
        }

        if (runner.IsServer) SpawnSessionState(runner);

        activeSession = new FusionActiveQuickMatchSession(runner);
        onResult?.Invoke(StartQuickMatchResult.Ok(activeSession));
    }

    public void CancelQuickMatch()
    {
        if (connectingRunner == null) return;

        var runner = connectingRunner;
        connectingRunner = null;
        if (runner.IsRunning) _ = runner.Shutdown();
        else UnityEngine.Object.Destroy(runner.gameObject);
    }

    // Host only: the single session-state object every client receives by replication.
    static void SpawnSessionState(NetworkRunner runner)
    {
        var prefab = GameAssets.Prefab("MatchmakingSessionState");
        if (prefab == null)
            Debug.LogError("[QuickMatchFusionService] MatchmakingSessionState.prefab not found (GameAssets, Resources).");
        else
            runner.Spawn(prefab, inputAuthority: null);
    }

    // Runs on every surviving peer. async (not a coroutine) because no MonoBehaviour survives
    // the old runner to host one.
    async Task HandleHostMigration(NetworkRunner deadRunner, HostMigrationToken token)
    {
        try
        {
            // Mid-match, keep a still copy of the arena on screen while the old objects go away
            // and the restored ones come in (HostLeftOverlay pauses on top of it).
            // (Already showing if HostLeftOverlay saw the host go silent first: keep that one.)
            if (MatchInProgress() && !FrozenWorld.IsShown) FrozenWorld.Capture(deadRunner);

            HostLost?.Invoke();
            activeSession?.Detach();
            activeSession = null;

            await deadRunner.Shutdown(true, ShutdownReason.HostMigration);

            // Photon may not have the new room ready yet, so retry a few times.
            for (int attempt = 1; attempt <= MigrationAttempts; attempt++)
            {
                var runner = runnerFactory.CreateRunner();
                var args = runnerFactory.BaseArgs(runner, gameId);
                args.HostMigrationToken = token;
                args.HostMigrationResume = QuickMatchRunnerFactory.RestoreSnapshot;
                args.IsVisible = false; // reconnects come by token, not matchmaking
                args.IsOpen = true;

                var result = await runner.StartGame(args);
                if (result.Ok)
                {
                    activeSession = new FusionActiveQuickMatchSession(runner);
                    SessionRestored?.Invoke(activeSession);
                    await ClearFrozenWorldWhenRestored();
                    return;
                }

                Debug.LogWarning($"[QuickMatchFusionService] Host migration attempt {attempt}/{MigrationAttempts} failed: {result.ShutdownReason}");
                if (runner != null) UnityEngine.Object.Destroy(runner.gameObject);
                await Task.Delay(MigrationRetryMilliseconds);
            }

            FrozenWorld.Clear();
            SessionFailed?.Invoke("Could not rejoin the match after the host left.");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            FrozenWorld.Clear();
            SessionFailed?.Invoke(e.Message);
        }
    }

    static bool MatchInProgress()
    {
        var timer = MatchTimerState.Instance;
        return timer != null && timer.Object != null && timer.Object.IsValid && !timer.Finished;
    }

    // The still copy goes the moment the restored cars exist (at once on the new host, once the
    // first state arrives on the others), so the two are never on screen together for long.
    // The old cars are destroyed by now, so any live entry in the roster is a restored one.
    static async Task ClearFrozenWorldWhenRestored()
    {
        float giveUpAt = Time.realtimeSinceStartup + 15f;
        while (FrozenWorld.IsShown && !AnyCarRestored() && Time.realtimeSinceStartup < giveUpAt)
            await Task.Yield();
        FrozenWorld.Clear();
    }

    static bool AnyCarRestored()
    {
        var cars = PlayerRoster.Active;
        for (int i = 0; i < cars.Count; i++)
            if (cars[i] != null) return true;
        return false;
    }
}
