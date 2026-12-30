using System;
using System.Collections;
using Thaka.Eqal;
using UnityEngine;

// Pays the energy for every match after the first one (01 Skills paid for the first before it opened Glow Tag).
// Only for a real account (GameLaunch.HasAccount): a guest and the admin never call the server.
//
// Before a new search (FIND MATCH, or Play Again on the results screen):
//   POST /games/end {"points":0}   closes anything still open
//   POST /games/start {"name":...} pays the next match
// A failed start (409 not enough energy, 401 session expired, or anything else) sends the player back to
// 01 Skills, which shows their energy. A paid start counts as used only once a match really starts (phase
// Starting), so leaving a lobby before the match begins doesn't charge again.
// Put it on LobbyIntegration.
public class MatchEnergyGate : MonoBehaviour
{
    [SerializeField] MatchmakingFlowController flow;

    bool paidStartUnused = true; // 01 Skills paid for the first match
    bool busy;

    void Awake()
    {
        if (flow == null) flow = FindFirstObjectByType<MatchmakingFlowController>();
    }

    void OnEnable()
    {
        MatchmakingFlowController.BeforeSearch = BeforeSearch;
        if (flow != null) flow.PhaseChanged += OnPhaseChanged;
    }

    void OnDisable()
    {
        if (MatchmakingFlowController.BeforeSearch == (Action<Action>)BeforeSearch) MatchmakingFlowController.BeforeSearch = null;
        if (flow != null) flow.PhaseChanged -= OnPhaseChanged;
    }

    void OnPhaseChanged(MatchmakingPhase phase)
    {
        if (phase == MatchmakingPhase.Starting) paidStartUnused = false;
    }

    void BeforeSearch(Action proceed)
    {
        if (!GameLaunch.HasAccount || paidStartUnused)
        {
            proceed();
            return;
        }
        if (!busy) StartCoroutine(PayNextMatch(proceed));
    }

    IEnumerator PayNextMatch(Action proceed)
    {
        busy = true;
        string token = AuthTokenStore.Instance.Token;

        GameEndResult end = null;
        yield return Services.Game.EndGame(token, 0, r => end = r);
        if (end != null && end.ResponseCode == 401)
        {
            busy = false;
            LeaveToLobby("Session expired (401 on /games/end)", signInAgain: true);
            yield break;
        }

        GameStartResult start = null;
        yield return Services.Game.StartGame(token, GameLaunch.Config, r => start = r);
        busy = false;

        if (start != null && start.Success)
        {
            paidStartUnused = true;
            proceed();
            yield break;
        }

        long code = start != null ? start.ResponseCode : 0;
        LeaveToLobby(code == 401 ? "Session expired (401 on /games/start)"
                   : code == 409 ? "Not enough energy (409 on /games/start)"
                   : $"/games/start failed ({code})", signInAgain: code == 401);
    }

    // The way out when the server says no: 01 Skills shows the player's energy and session.
    public static void LeaveToLobby(string reason, bool signInAgain = false)
    {
        Debug.LogWarning($"[MatchEnergyGate] {reason} - back to 01 Skills.");
        if (signInAgain && EqalGame.Entered) EqalGame.Exit(EqalExit.SignInAgain);
        else GameLaunch.ReturnToLobby();
    }
}
