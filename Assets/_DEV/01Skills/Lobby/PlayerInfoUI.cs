using System.Collections;
using TMPro;
using UnityEngine;

// Shows the local lobby player's name and level in existing TMP texts.
//   name  = --playerName (DataTransferHandler.playerName), or "Player" if empty
//   level = --level, replaced by PlayerDataStore.Level whenever progress arrives
//           (e.g. POST /games/end returns new progress, so the level can rise after a match)
// If --level is missing but a token exists, fetches GET /users/progress once per session.
// Either text may be left empty.
public class PlayerInfoUI : MonoBehaviour
{
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text levelText;
    [SerializeField] string fallbackName = "Player";
    [Tooltip("{0} = level number.")]
    [SerializeField] string levelFormat = "LV. {0}";
    [Tooltip("Hide the level text while the level is unknown (0).")]
    [SerializeField] bool hideUnknownLevel = true;

    static bool fetchStarted;   // one progress request per session, however many PlayerInfoUIs exist
    internal static void ResetStatics() => fetchStarted = false;

    void Awake() => PlayerDataStore.OnProgressChanged += Refresh;
    void OnDestroy() => PlayerDataStore.OnProgressChanged -= Refresh;

    void Start()
    {
        Refresh();

        bool levelMissing = DataTransferHandler.playerLevel <= 0;
        if (levelMissing && !fetchStarted && GameLaunch.HasAccount && !PlayerDataStore.Instance.HasProgress)
        {
            fetchStarted = true;
            StartCoroutine(FetchProgress(AuthTokenStore.Instance.Token));
        }
    }

    void Refresh()
    {
        if (nameText != null)
            nameText.text = string.IsNullOrWhiteSpace(DataTransferHandler.playerName) ? fallbackName : DataTransferHandler.playerName;

        if (levelText != null)
        {
            int level = PlayerLobbyProfile.LocalLevel;
            bool show = level > 0 || !hideUnknownLevel;
            levelText.gameObject.SetActive(show);
            if (show) levelText.text = string.Format(levelFormat, level);
        }
    }

    // The request itself lives in UserProgressApi (shared with UserProgressSync).
    static IEnumerator FetchProgress(string token)
    {
        yield return UserProgressApi.Fetch(token, (progress, code) =>
        {
            if (progress != null) PlayerDataStore.Instance.SetProgress(progress);
        });
    }
}
