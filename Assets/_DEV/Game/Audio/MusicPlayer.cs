using UnityEngine;

// The background soundtrack (the desert environment): one track on repeat for the whole session (menu, lobby,
// match, pause, results), 2D, never restarted. Visual-free and local (no networking).
//
// Volume = baseVolume x the Music slider (GameAudioSettings.Music) x 01 Skills' master volume (GameLaunch.Volume,
// 1 when 01 Skills sent none) x the match level while a match is on. It ignores AudioListener.volume, which the
// Sound Effects slider drives, so each slider controls only its own sounds.
//
// The track itself is very quiet, so the AudioSource goes through MusicMixer (its Master group adds the gain).
// It is a little louder in the lobby / matchmaking and fades down to In Match Level when the match starts.
// Put it on a scene object with the AudioSource.
[RequireComponent(typeof(AudioSource))]
public class MusicPlayer : MonoBehaviour
{
    [SerializeField] AudioClip track;
    [Tooltip("Level at Music slider 100% and 01 Skills volume 100%, in the lobby / matchmaking.")]
    [SerializeField, Range(0f, 1f)] float baseVolume = 1f;
    [Tooltip("Optional: found automatically. Tells lobby from match.")]
    [SerializeField] MatchmakingFlowController flow;
    [Tooltip("Multiplier while a match is on (0.7 = 3 dB below the lobby).")]
    [SerializeField, Range(0f, 1f)] float inMatchLevel = 0.7f;
    [Tooltip("Seconds to fade between the lobby and match levels.")]
    [SerializeField, Min(0.01f)] float fadeSeconds = 1.5f;

    AudioSource source;
    float matchFactor = 1f; // 1 in the lobby, fades to inMatchLevel in a match

    void Awake()
    {
        source = GetComponent<AudioSource>();
        source.clip = track;
        source.loop = true;                 // on repeat
        source.playOnAwake = false;
        source.spatialBlend = 0f;           // 2D
        source.ignoreListenerVolume = true; // not affected by the Sound Effects slider
        source.ignoreListenerPause = true;  // keeps playing if anything pauses the listener

        GameAudioSettings.EnsureLoaded();
        if (flow == null) flow = FindFirstObjectByType<MatchmakingFlowController>();
        matchFactor = InMatch ? inMatchLevel : 1f;
        ApplyVolume();
    }

    void Start()
    {
        if (track != null && !source.isPlaying) source.Play();
    }

    // The Music slider applies at once; only the lobby <-> match change fades.
    void Update()
    {
        float target = InMatch ? inMatchLevel : 1f;
        matchFactor = Mathf.MoveTowards(matchFactor, target, (1f - inMatchLevel) * Time.unscaledDeltaTime / fadeSeconds);
        ApplyVolume();
    }

    bool InMatch => flow != null && !flow.Phase.IsPreMatch();

    void ApplyVolume() => source.volume = baseVolume * GameAudioSettings.Music * GameLaunch.Volume * matchFactor;
}
