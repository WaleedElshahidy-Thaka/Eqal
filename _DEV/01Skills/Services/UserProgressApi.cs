using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// GET /users/progress: the signed-in player's progress (level, coins, energy...) straight from the server.
// Used by UserProgressSync when Glow Tag opens, so the level is right before the first match (until then the only
// other source is --level from 01 Skills, which can be missing or out of date).
// Never logs the token.
public static class UserProgressApi
{
    public static string Url => GameService.BASE_URL + "/users/progress";

    /// <summary>Calls back with the progress (null on failure) and the HTTP status code.</summary>
    public static IEnumerator Fetch(string token, Action<PlayerProgress, long> onResult)
    {
        using (var request = UnityWebRequest.Get(Url))
        {
            request.SetRequestHeader("Authorization", $"Bearer {token}");
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[UserProgressApi] GET /users/progress failed: {request.error} (code {request.responseCode})");
                onResult?.Invoke(null, request.responseCode);
                yield break;
            }

            PlayerProgress progress = null;
            try { progress = Parse(request.downloadHandler != null ? request.downloadHandler.text : ""); }
            catch (Exception ex) { Debug.LogWarning($"[UserProgressApi] Could not read the progress: {ex.Message}"); }
            if (progress == null) Debug.LogWarning("[UserProgressApi] The response had no recognisable progress object.");
            onResult?.Invoke(progress, request.responseCode);
        }
    }

    // The exact shape isn't confirmed, so accept: {"progress":{...}}, {"data":{"progress":{...}}},
    // {"data":{...}} or the progress object itself. JsonUtility never returns null nested objects,
    // so the key names decide which shape it is.
    public static PlayerProgress Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        if (json.Contains("\"data\""))
        {
            if (json.Contains("\"progress\"")) return JsonUtility.FromJson<DataProgressWrapper>(json).data.progress;
            return JsonUtility.FromJson<DataWrapper>(json).data;
        }
        if (json.Contains("\"progress\"")) return JsonUtility.FromJson<ProgressWrapper>(json).progress;
        if (json.Contains("\"level\"")) return JsonUtility.FromJson<PlayerProgress>(json);
        return null;
    }

    [Serializable] class ProgressWrapper { public PlayerProgress progress; }
    [Serializable] class DataWrapper { public PlayerProgress data; }
    [Serializable] class DataProgressWrapper { public ProgressWrapper data; }
}
