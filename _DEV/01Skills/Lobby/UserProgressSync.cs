using UnityEngine;

// When Glow Tag opens with a real account, asks the server once for the player's progress (GET /users/progress)
// and puts it in PlayerDataStore. Every level display (lobby seat, lobby list, in-match name tag, the level other
// players see) already follows PlayerDataStore, so the right level shows from the first open.
//
// Why: until this reply, the only level source is --level from 01 Skills, which an older 01 Skills does not send
// and which can be out of date; the first server progress used to arrive only with /games/end, after a match.
// --level still shows at once; the server value replaces it as soon as it arrives. Guest and admin: no call.
// Put it on LobbyIntegration (after LobbyArgsReader, which hands over the token).
public class UserProgressSync : MonoBehaviour
{
    static bool requested; // once per session (the scene is not reloaded, but be safe)

    void Start()
    {
        if (requested || !GameLaunch.HasAccount) return;
        requested = true;
        StartCoroutine(UserProgressApi.Fetch(AuthTokenStore.Instance.Token, OnProgress));
    }

    void OnProgress(PlayerProgress progress, long code)
    {
        if (progress == null) return; // logged by UserProgressApi; --level stays
        if (PlayerDataStore.Instance.HasProgress)
        {
            // /games/end already answered (newer than this reply): keep it.
            Debug.Log("[UserProgressSync] Progress already up to date; startup reply ignored.");
            return;
        }
        PlayerDataStore.Instance.SetProgress(progress);
        Debug.Log($"[UserProgressSync] GET /users/progress -> {code}, level {progress.level} (was --level {GameLaunch.Level})");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetStatics() => requested = false;
}
