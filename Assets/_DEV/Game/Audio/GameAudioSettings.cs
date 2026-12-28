using UnityEngine;
using UnityEngine.Audio;

// Music and sound-effects volume, 0..1, saved between sessions (PlayerPrefs) and applied on start.
//
// Mixer (MusicMixer, assigned on PauseUI): the music source goes to its "Music" group, every other sound to
// its "SFX" group, whose Volume is exposed as "SFXVolume" - the Sound Effects slider drives that.
// Music is always applied by MusicPlayer itself (source volume, through the Changed event), so the Music group
// keeps its fixed gain. Without a mixer, the SFX value drives AudioListener.volume instead - but that also
// turns down anything routed through a mixer (ignoreListenerVolume doesn't apply there), so keep the mixer set.
public static class GameAudioSettings
{
    public enum Channel { Music, SoundEffects }

    // Raised whenever a channel's volume is applied (start, slider). MusicPlayer listens.
    public static event System.Action<Channel> Changed;

    const string MusicKey = "Glowtag.MusicVolume";
    const string SfxKey = "Glowtag.SfxVolume";

    public static AudioMixer Mixer { get; private set; }
    public static string SfxParameter = "SFXVolume";

    public static float Music { get; private set; } = 1f;
    public static float SoundEffects { get; private set; } = 0.8f;

    static bool loaded;

    // Called once by PauseUI on start. Safe to call again.
    public static void Init(AudioMixer mixer)
    {
        Mixer = mixer;
        // With the mixer, SFX goes through its SFXVolume, never the listener: undo any listener volume set before
        // (EnsureLoaded without a mixer), or it would still turn the music down too.
        if (mixer != null) AudioListener.volume = 1f;
        Load();
        Apply(Channel.Music);
        Apply(Channel.SoundEffects);
    }

    // Loads and applies the saved volumes once, at game start, whether or not the pause menu has set up yet
    // (MusicPlayer calls it). Safe to call again.
    public static void EnsureLoaded()
    {
        if (loaded) return;
        Load();
        Apply(Channel.Music);
        Apply(Channel.SoundEffects);
    }

    static void Load()
    {
        if (loaded) return;
        Music = PlayerPrefs.GetFloat(MusicKey, Music);
        SoundEffects = PlayerPrefs.GetFloat(SfxKey, SoundEffects);
        // 01 Skills' volume wins at each start; the in-game slider can still change it during play.
        if (GameLaunch.HasVolume) SoundEffects = GameLaunch.Volume;
        loaded = true;
    }

    public static float Get(Channel channel) => channel == Channel.Music ? Music : SoundEffects;

    public static void Set(Channel channel, float value)
    {
        value = Mathf.Clamp01(value);
        if (channel == Channel.Music) { Music = value; PlayerPrefs.SetFloat(MusicKey, value); }
        else { SoundEffects = value; PlayerPrefs.SetFloat(SfxKey, value); }
        Apply(channel);
    }

    public static void Save() => PlayerPrefs.Save();

    static void Apply(Channel channel)
    {
        // Music: MusicPlayer applies it on Changed. Sound effects: the mixer's SFX group (or the listener).
        if (channel == Channel.SoundEffects)
        {
            float value = Get(channel);
            if (Mixer != null)
            {
                // Mixer volume is in decibels: 1 -> 0 dB, 0.5 -> -6 dB, 0 -> silent (-80 dB).
                float db = value <= 0.0001f ? -80f : Mathf.Log10(value) * 20f;
                Mixer.SetFloat(SfxParameter, db);
            }
            else AudioListener.volume = value;
        }

        Changed?.Invoke(channel);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetStatics() { Mixer = null; loaded = false; }
}
