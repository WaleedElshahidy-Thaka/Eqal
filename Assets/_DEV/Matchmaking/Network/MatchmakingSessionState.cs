using System;
using Fusion;
using UnityEngine;

// One per Quick Match session, spawned by the host. The host uses it to decide when the match
// starts, from the replicated per-player state:
//   the countdown reaches 0 (MatchStartRule)      -> start, bots fill the empty seats
//   120 s for one player, 15 s less for each extra player in the lobby - full or not, solo or not
// It also freezes the cars after a host migration until players are back, then resumes everyone
// on the same tick.
public class MatchmakingSessionState : NetworkBehaviour, IAfterHostMigration
{
    // Declaration order is the network layout - keep it stable.
    [Networked] public NetworkBool MatchStarting { get; set; }
    [Networked] public int BotCount { get; set; }
    [Networked] NetworkBool Migrating { get; set; }       // set by the new host until reconnects are settled
    [Networked] int MigratedAtTick { get; set; }
    [Networked] public NetworkBool Frozen { get; set; }   // cars held still while players reconnect
    [Networked] int ResumeAtTick { get; set; }            // 0 = still waiting for players
    // Solo with bots: the pause menu really pauses (PauseUI). Appended - keep it last.
    [Networked] public NetworkBool Paused { get; set; }
    // The match's arena: ArenaManager index + 1 (0 = not chosen yet). Set once, at TriggerStart; every
    // machine loads it locally. Appended - keep it last.
    [Networked] public int ArenaIndex { get; set; }

    // Everything that moves or counts holds still: a host migration, or a solo pause.
    public bool Halted => Frozen || Paused;

    // The instance on this peer (host and clients alike).
    public static MatchmakingSessionState Local;

    // Host only: raised once every object from the old host's snapshot exists again.
    public static event Action<NetworkRunner> HostMigrationRestored;

    // Seconds until play resumes; -1 while still waiting for players (the UI shows no number).
    public float ResumeSecondsRemaining
    {
        get
        {
            if (!Frozen) return 0f;
            if (ResumeAtTick == 0) return -1f;
            int now = Runner.Tick;
            return Mathf.Max(0f, (ResumeAtTick - now) * Runner.DeltaTime);
        }
    }

    public override void Spawned()
    {
        Local = this;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (Local == this) Local = null;
    }

    // Host only (no allocations - runs every tick).
    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority) return;

        if (Migrating) TickMigration();
        if (Frozen || MatchStarting) return;

        TickLobby();
    }

    // Host only. Closes the session to newcomers, fills the empty seats with bots, and releases
    // every car. Order matters and reads top to bottom:
    //   1. Close the session: nobody new can find or join it.
    //   2. MatchStarting: a connection that was already mid-join and lands after this point gets no
    //      car (PlayerLobbySpawner.Seat ignores it), so it can never take a seat.
    //   3. Only then fill the free seats with bots - the seat list can no longer change under us.
    public void TriggerStart(int botCount)
    {
        CloseSession();

        // The arena every machine now loads: the map most players picked (FD-12 §3). Before
        // MatchStarting, so the seated players are exactly the ones still searching.
        var arenas = ArenaManager.Instance;
        ArenaIndex = arenas != null ? arenas.ChooseArenaForMatch() + 1 : 0;

        MatchStarting = true;

        // Bots take the seats nobody is sitting in, so the field is always MaxPlayers (FD-07).
        // BotCount records how many were actually seated.
        BotCount = BotFill.SpawnBots(Runner, botCount);

        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
            if (players[i].IsSearching) players[i].CanMove = true;
    }

    // ─── Lobby ──────────────────────────────────────────────────────────

    // Every case goes through the same countdown (MatchStartRule); a full lobby no longer starts
    // instantly, it just has the shortest countdown.
    void TickLobby()
    {
        int searching = PlayerRoster.CountSearching();
        if (searching == 0) return;

        if (searching == 1)
        {
            ResetLoneSearcher(); // a ready vote means nothing alone - clear it

            // Alone: only the 120 s timer here. START WITH BOTS comes in as an RPC.
            if (MatchStartRule.ShouldStartAlone(LoneSearcherElapsedSeconds()))
                TriggerStart(MatchmakingConfig.MaxPlayers - 1);
            return;
        }

        MarkSearchersFound();

        // Together: the lobby's shared timer. After 30 s, everyone searching having voted READY
        // starts it early (someone still in their 3 s "joining" countdown hasn't voted yet, so it
        // waits for them); at 120 s it starts regardless.
        if (MatchStartRule.ShouldStartTogether(PlayerRoster.SharedElapsedSeconds(), PlayerRoster.AllSearchingReady()))
            TriggerStart(MatchmakingConfig.MaxPlayers - searching);
    }

    static float LoneSearcherElapsedSeconds()
    {
        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
            if (players[i].IsSearching) return players[i].SearchElapsedSeconds;
        return 0f;
    }

    // A lone searcher's ready flag is meaningless and any countdown's partner has left.
    void ResetLoneSearcher()
    {
        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
        {
            if (!players[i].IsSearching) continue;
            players[i].IsReady = false;
            players[i].AbortFoundCountdown();
        }
    }

    void MarkSearchersFound()
    {
        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
            if (players[i].IsSearching) players[i].MarkFound(Runner.Tick);
    }

    // No late joins: a running match is hidden from matchmaking and closed.
    void CloseSession()
    {
        Runner.SessionInfo.IsVisible = false;
        Runner.SessionInfo.IsOpen = false;
    }

    // ─── Host migration ─────────────────────────────────────────────────

    // New host, right after restoring from the old host's snapshot.
    public void AfterHostMigration()
    {
        if (!Object.HasStateAuthority) return;

        Migrating = true;
        MigratedAtTick = Runner.Tick;
        ResumeAtTick = 0;
        Frozen = MatchStarting;

        // The old host is the one player certainly not coming back.
        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
            if (players[i].WasHost) players[i].HandToBot();

        // Reconnects come by token, so the session stays invisible mid-match but open.
        Runner.SessionInfo.IsVisible = !MatchStarting;
        Runner.SessionInfo.IsOpen = true;

        HostMigrationRestored?.Invoke(Runner);
    }

    void TickMigration()
    {
        int now = Runner.Tick;
        bool windowClosed = (now - MigratedAtTick) * Runner.DeltaTime >= MatchmakingConfig.ReconnectWindowSeconds;

        if (!MatchStarting)
        {
            if (windowClosed) FinishLobbyMigration();
            return;
        }

        if (!Frozen) return;

        if (ResumeAtTick == 0)
        {
            if (!PlayerRoster.AnyOwnerMissing() || windowClosed)
                ResumeAtTick = now + Mathf.CeilToInt(MatchmakingConfig.ResumeCountdownSeconds * Runner.TickRate);
            return;
        }

        if (now >= ResumeAtTick) ResumeMatch();
    }

    // In the lobby: cars whose players never came back are removed.
    void FinishLobbyMigration()
    {
        var players = PlayerRoster.Active;
        for (int i = players.Count - 1; i >= 0; i--) // reverse: Despawn removes from the list
            if (players[i].IsBot) Runner.Despawn(players[i].Object);
        Migrating = false;
    }

    // Mid-match: anyone still missing is a bot for the rest of the round.
    void ResumeMatch()
    {
        var players = PlayerRoster.Active;
        for (int i = 0; i < players.Count; i++)
            if (players[i].IsBot) players[i].HandToBot(announceLeft: true); // only players never back are announced

        Frozen = false;
        ResumeAtTick = 0;
        Migrating = false;
        CloseSession();
    }
}
