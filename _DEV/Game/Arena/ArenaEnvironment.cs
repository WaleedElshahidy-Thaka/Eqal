using System;
using UnityEngine;
using UnityEngine.Rendering;

// The look of one arena: sky, ambient light, fog and reflections. Unity only applies these
// "Lighting > Environment" settings from the ACTIVE scene, and arenas are loaded additively on top of
// the base scene, so each arena keeps a copy here and ArenaManager applies it when the arena is in use
// (and puts the lobby's settings back when it is unloaded).
//
// Lives in each arena scene, on the ArenaEnvironment object. Right-click the component >
// "Capture From This Scene" with the arena open on its own (so it is the active scene) to refresh it.
public class ArenaEnvironment : MonoBehaviour
{
    [SerializeField] EnvironmentSettings settings = new EnvironmentSettings();

    [Tooltip("The arena's main directional light, used as RenderSettings.sun (sun flare, sky).")]
    [SerializeField] Light sun;

    public void Apply() => settings.Apply(sun);

#if UNITY_EDITOR
    [ContextMenu("Capture From This Scene")]
    public void CaptureFromActiveScene()
    {
        UnityEditor.Undo.RecordObject(this, "Capture Arena Environment");
        settings = EnvironmentSettings.Capture();
        if (RenderSettings.sun != null) sun = RenderSettings.sun;
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}

// A copy of the per-scene RenderSettings that matter at runtime.
[Serializable]
public class EnvironmentSettings
{
    public Material skybox;
    public AmbientMode ambientMode = AmbientMode.Skybox;
    public Color ambientSkyColor = Color.gray;
    public Color ambientEquatorColor = Color.gray;
    public Color ambientGroundColor = Color.gray;
    public Color ambientLight = Color.gray;
    public float ambientIntensity = 1f;
    [Tooltip("The baked ambient probe (spherical harmonics, 27 numbers). Empty = recomputed from the sky.")]
    public float[] ambientProbe = new float[0];

    public bool fog;
    public Color fogColor = Color.gray;
    public FogMode fogMode = FogMode.ExponentialSquared;
    public float fogDensity = 0.01f;
    public float fogStartDistance;
    public float fogEndDistance = 300f;

    public DefaultReflectionMode defaultReflectionMode = DefaultReflectionMode.Skybox;
    public float reflectionIntensity = 1f;
    public Texture customReflectionTexture;

    public static EnvironmentSettings Capture()
    {
        var s = new EnvironmentSettings
        {
            skybox = RenderSettings.skybox,
            ambientMode = RenderSettings.ambientMode,
            ambientSkyColor = RenderSettings.ambientSkyColor,
            ambientEquatorColor = RenderSettings.ambientEquatorColor,
            ambientGroundColor = RenderSettings.ambientGroundColor,
            ambientLight = RenderSettings.ambientLight,
            ambientIntensity = RenderSettings.ambientIntensity,
            fog = RenderSettings.fog,
            fogColor = RenderSettings.fogColor,
            fogMode = RenderSettings.fogMode,
            fogDensity = RenderSettings.fogDensity,
            fogStartDistance = RenderSettings.fogStartDistance,
            fogEndDistance = RenderSettings.fogEndDistance,
            defaultReflectionMode = RenderSettings.defaultReflectionMode,
            reflectionIntensity = RenderSettings.reflectionIntensity,
            customReflectionTexture = RenderSettings.customReflectionTexture,
        };

        var probe = RenderSettings.ambientProbe;
        s.ambientProbe = new float[27];
        for (int channel = 0; channel < 3; channel++)
            for (int coefficient = 0; coefficient < 9; coefficient++)
                s.ambientProbe[channel * 9 + coefficient] = probe[channel, coefficient];
        return s;
    }

    public void Apply(Light sun)
    {
        RenderSettings.skybox = skybox;
        RenderSettings.ambientMode = ambientMode;
        RenderSettings.ambientSkyColor = ambientSkyColor;
        RenderSettings.ambientEquatorColor = ambientEquatorColor;
        RenderSettings.ambientGroundColor = ambientGroundColor;
        RenderSettings.ambientLight = ambientLight;
        RenderSettings.ambientIntensity = ambientIntensity;
        RenderSettings.fog = fog;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogMode = fogMode;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.fogStartDistance = fogStartDistance;
        RenderSettings.fogEndDistance = fogEndDistance;
        RenderSettings.defaultReflectionMode = defaultReflectionMode;
        RenderSettings.reflectionIntensity = reflectionIntensity;
        if (customReflectionTexture != null) RenderSettings.customReflectionTexture = customReflectionTexture;
        RenderSettings.sun = sun;

        if (ambientProbe != null && ambientProbe.Length == 27)
        {
            var probe = new SphericalHarmonicsL2();
            for (int channel = 0; channel < 3; channel++)
                for (int coefficient = 0; coefficient < 9; coefficient++)
                    probe[channel, coefficient] = ambientProbe[channel * 9 + coefficient];
            RenderSettings.ambientProbe = probe;
        }
        else
        {
            DynamicGI.UpdateEnvironment(); // no stored probe: derive ambient light from the sky
        }
    }
}
