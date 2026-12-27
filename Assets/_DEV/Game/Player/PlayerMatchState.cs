using Fusion;
using UnityEngine;

// Matchmaking state of one car: searching / found / in lobby / ready / allowed to move, plus who
// owns it. Separate from PlayerMovement on purpose: "may I move" vs "how do I drive".
// Clients request changes via RPC; the host (State Authority) writes them.
[RequireComponent(typeof(PlayerMovement))]
public class PlayerMatchState : NetworkBehaviour, IAfterHostMigration
{
    // Declaration order is the network layout - keep it stable.
    [Networked] public NetworkBool IsSearching { get; set; }
    [Networked] public NetworkBool IsReady { get; set; }
    [Networked] public NetworkBool CanMove { get; set; }
    [Networked] public NetworkString<_32> DisplayName { get; set; }
    // PlayerIdentity install id of the owner - survives host migration, unlike PlayerRef. Empty = bot.
    [Networked] public NetworkString<_32> OwnerToken { get; set; }
    // The old host never comes back after a migration, so its car goes to the bot driver at once.
    [Networked] public NetworkBool WasHost { get; set; }
    [Networked] int SearchStartTick { get; set; }
    [Networked] int FoundTick { get; set; } // tick the host paired this searcher; 0 = not yet
    [Networked] public int CrownTicks { get; set; }
    [Networked] public int Score { get; set; }
    // Lobby seat / start anchor, 0..SlotCount-1. Stable for the whole match, for players and bots -
    // the "stable slot index" FD-07 uses as a bot's ParticipantRef. Appended - keep it last.
    [Networked] public int Slot { get; set; }
    // Match stats for the results screen (FD-01 tie-breaks and superlatives). Host-written, replicated,
    // so every peer builds the same final board. Appended - keep them last, in this order.
    [Networked] public int LongestHoldTicks { get; set; }  // longest single possession
    [Networked] public int CurrentHoldTicks { get; set; }  // the possession running now (0 when not holding)
    [Networked] public int Steals { get; set; }            // Crown taken from another car
    [Networked] public int Slams { get; set; }             // contacts that spun the other car out
    [Networked] public float DistanceDriven { get; set; }  // metres, flat, while the clock runs
    // The arena this player's machine has loaded (MatchmakingSessionState.ArenaIndex, 1-based; 0 = none).
    // The host waits for every player before starting the match. Appended - keep it last.
    [Networked] public int LoadedArena { get; set; }
    // FD-12: the maps this player picked on the World Map - one bit per ArenaManager index (0 = none sent).
    // Sent when the search starts; the host counts them at TriggerStart. Appended - keep it last.
    [Networked] public int MapPicks { get; set; }


    public bool IsFound => IsSearching && FoundTick != 0;
    public bool InLobby => IsFound && LobbyJoinSecondsRemaining <= 0f;
    public bool IsBot => Object.InputAuthority == PlayerRef.None;


    // Networked properties are only readable between Spawned and Despawned. Unity callbacks
    // (LateUpdate) can outlive the runner during a host migration, so they check this first.
    public bool HasState { get; private set; }

    // Every peer counts the same countdown from the same host-stamped tick, so all cars appear together.
    public float LobbyJoinSecondsRemaining
    {
        get
        {
            if (!IsFound || Runner == null) return 0f;
            return Mathf.Max(0f, MatchmakingConfig.LobbyJoinCountdownSeconds - ElapsedSince(FoundTick));
        }
    }

    public float SearchElapsedSeconds
    {
        get
        {
            if (!IsSearching || Runner == null) return 0f;
            return Mathf.Clamp(ElapsedSince(SearchStartTick), 0f, MatchmakingConfig.SearchDurationSeconds);
        }
    }

    bool wasMine;

    float ElapsedSince(int tick)
    {
        int now = Runner.Tick;
        return (now - tick) * Runner.DeltaTime;
    }

    public override void Spawned()
    {
        HasState = true;
        PlayerRoster.Register(this);
        RefreshOwnership();
        PlayerRoster.NotifyChanged();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        HasState = false;
        PlayerRoster.Unregister(this);
        PlayerRoster.NotifyChanged();
    }

    // Input authority changes at runtime (host migration hand-back, player leaving) and Fusion
    // has no callback for it, so it's polled: one bool compare per car per frame.
    public override void Render()
    {
        if (Object.HasInputAuthority == wasMine) return;
        RefreshOwnership();
        PlayerRoster.NotifyChanged();
    }

    void RefreshOwnership()
    {
        wasMine = Object.HasInputAuthority;
        PlayerRoster.SetOwnership(this, wasMine);

        // The host spawns every car and doesn't know our name until we send it.
        if (wasMine) RPC_SetDisplayName(PlayerIdentity.LocalDisplayName);
    }

    // ─── Client requests (run on the host) ──────────────────────────────

    // alreadyElapsedSeconds back-dates the timer so it continues from the local one started at the click.
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_SetSearching(NetworkBool searching, float alreadyElapsedSeconds)
    {
        if (searching && !IsSearching)
            SearchStartTick = Runner.Tick - Mathf.RoundToInt(Mathf.Max(0f, alreadyElapsedSeconds) * Runner.TickRate);
        IsSearching = searching;
        if (!searching)
        {
            IsReady = false;
            FoundTick = 0;
        }
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_SetReady(NetworkBool ready)
    {
        IsReady = ready;
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_SetDisplayName(string name)
    {
        DisplayName = name;
    }

    // Sent with the search (FusionActiveQuickMatchSession.SetSearching). Can't change while searching:
    // the World Map is locked then.
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_SetMapPicks(int picks)
    {
        MapPicks = picks;
    }

    // Sent by ArenaManager once the match's arena scene is loaded on this machine.
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_ReportArenaLoaded(int arenaIndex)
    {
        LoadedArena = arenaIndex;
    }

    // Solo only: honoured when exactly one player is searching.
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_RequestStartWithBots()
    {
        // Only alone, and only once the choice has unlocked (30 s) - the host checks, not the button.
        int searchingCount = PlayerRoster.CountSearching();
        if (searchingCount != 1 || !IsSearching) return;
        if (!MatchStartRule.ChoiceUnlocked(SearchElapsedSeconds)) return;
        MatchmakingSessionState.Local?.TriggerStart(MatchmakingConfig.MaxPlayers - searchingCount);
    }

    // ─── Host-only commands ─────────────────────────────────────────────

    // Stamps once, so a later joiner doesn't restart everyone's countdown.
    public void MarkFound(int tick)
    {
        if (FoundTick == 0) FoundTick = tick;
    }

    // The partner left before the countdown finished: back to plain searching.
    public void AbortFoundCountdown()
    {
        if (IsFound && !InLobby) FoundTick = 0;
    }

    // Raised on every peer when a player's car is handed to the bot mid-match (announceLeft): the car and
    // the name the player had, for the event feed ("<name> has left the match").
    public static event System.Action<PlayerMatchState, string> PlayerLeftMatch;

    const string BotNamePrefix = "Bot "; // language-free on the network; PlayerNames shows it per language

    // The player is gone for good - this car is bot-driven from now on, under a bot name.
    // announceLeft: tell every peer (event feed). Not for the old host - the Host Left overlay covers that.
    public void HandToBot(bool announceLeft = false)
    {
        // A player's car carries their install token; a car that was always a bot has none and keeps its name.
        bool wasPlayer = OwnerToken.Length > 0;
        if (wasPlayer)
        {
            if (announceLeft) RPC_AnnounceLeft(DisplayName.ToString());
            DisplayName = BotNamePrefix + NextBotNumber();
        }

        OwnerToken = "";
        WasHost = false;
        IsReady = false;
        if (Object.InputAuthority != PlayerRef.None) Object.RemoveInputAuthority();
    }

    // One past the highest "Bot N" already on the field, so a taken-over car never repeats a bot's name.
    int NextBotNumber()
    {
        int highest = 0;
        var cars = PlayerRoster.Active;
        for (int i = 0; i < cars.Count; i++)
        {
            var car = cars[i];
            if (car == null || car == this || !car.HasState) continue;
            string name = car.DisplayName.ToString();
            if (name.StartsWith(BotNamePrefix) && int.TryParse(name.Substring(BotNamePrefix.Length), out int n))
                highest = Mathf.Max(highest, n);
        }
        return highest + 1;
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    void RPC_AnnounceLeft(string playerName)
    {
        PlayerLeftMatch?.Invoke(this, playerName);
    }

    // Ticks belong to the old runner, so tick-based timers are re-based on the new host.
    // Search timers restart; a player already found goes straight into the lobby.
    public void AfterHostMigration()
    {
        if (!Object.HasStateAuthority) return;

        int now = Runner.Tick;
        if (IsSearching) SearchStartTick = now;
        if (FoundTick != 0) FoundTick = now - Mathf.CeilToInt(MatchmakingConfig.LobbyJoinCountdownSeconds * Runner.TickRate);
    }
}