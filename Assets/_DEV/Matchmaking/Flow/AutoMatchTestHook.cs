using UnityEngine;

// TEST ONLY - does nothing unless the game is started with --autoMatch=true.
// Lets a build join a Quick Match with nobody at the keyboard (e.g. a second peer on the same PC
// for a host-migration test): it presses Quick Match once the lobby is idle, then READY once it
// is seated in a lobby.
public class AutoMatchTestHook : MonoBehaviour
{
    const float StartDelaySeconds = 3f;

    MatchmakingFlowController flow;
    float idleSince = -1f;
    bool searched;
    bool readied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (LaunchArgs.Get("autoMatch", "") != "true") return;
        var go = new GameObject("AutoMatchTestHook");
        DontDestroyOnLoad(go);
        go.AddComponent<AutoMatchTestHook>();
        Debug.Log("[AutoMatchTestHook] --autoMatch=true: will search and ready up on its own.");
    }

    void Update()
    {
        if (flow == null) flow = FindFirstObjectByType<MatchmakingFlowController>();
        if (flow == null) return;

        if (!searched)
        {
            if (flow.Phase != MatchmakingPhase.Idle) { idleSince = -1f; return; }
            if (idleSince < 0f) idleSince = Time.unscaledTime;
            if (Time.unscaledTime - idleSince < StartDelaySeconds) return;
            searched = true;
            Debug.Log("[AutoMatchTestHook] Quick Match");
            flow.FindMatch();
            return;
        }

        var session = flow.Session;
        if (!readied && session != null && session.InLobby && session.IsSearching && !session.IsReady)
        {
            readied = true;
            Debug.Log("[AutoMatchTestHook] READY");
            flow.ToggleReady();
        }
    }
}
