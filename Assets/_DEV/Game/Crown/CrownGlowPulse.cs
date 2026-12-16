using UnityEngine;

// Makes the crown's gold glow breathe: the material's Glow Color (TrimNormal_4M "_GlowColor") goes up and down
// between Min and Max of its authored value, with a slight random flicker on top, and the gold light above
// follows the same level.
//
// Per renderer (MaterialPropertyBlock): the material asset itself is never changed at runtime.
// Purely local and visual - no networking. Put it on the crown model (the object with the MeshRenderer).
[RequireComponent(typeof(Renderer))]
public class CrownGlowPulse : MonoBehaviour
{
    static readonly int GlowColor = Shader.PropertyToID("_GlowColor");

    [Tooltip("Optional: the gold light above the crown; its intensity follows the glow.")]
    [SerializeField] Light glowLight;
    [Tooltip("Lowest glow, as a fraction of the material's Glow Color.")]
    [SerializeField, Min(0f)] float minLevel = 0.55f;
    [Tooltip("Highest glow, as a fraction of the material's Glow Color.")]
    [SerializeField, Min(0f)] float maxLevel = 1.35f;
    [Tooltip("Up-and-down cycles per second.")]
    [SerializeField, Min(0f)] float pulsesPerSecond = 0.9f;
    [Tooltip("Extra random flicker on top (0 = smooth pulse only).")]
    [SerializeField, Range(0f, 0.5f)] float flicker = 0.12f;
    [Tooltip("How fast the random flicker changes.")]
    [SerializeField, Min(0f)] float flickerSpeed = 7f;

    Renderer target;
    MaterialPropertyBlock block;
    Color baseGlow;
    float baseLightIntensity;
    float seed;

    void Awake()
    {
        target = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        var material = target.sharedMaterial;
        baseGlow = material != null && material.HasProperty(GlowColor) ? material.GetColor(GlowColor) : Color.black;
        if (glowLight != null) baseLightIntensity = glowLight.intensity;
        seed = Random.value * 100f; // crowns (if ever more than one) don't pulse in step
    }

    void OnDisable()
    {
        // Back to the material's own glow and the light's authored intensity.
        if (target != null) target.SetPropertyBlock(null);
        if (glowLight != null) glowLight.intensity = baseLightIntensity;
    }

    void Update()
    {
        float t = Time.time;
        float pulse = 0.5f + 0.5f * Mathf.Sin((t + seed) * pulsesPerSecond * 2f * Mathf.PI);
        float noise = (Mathf.PerlinNoise(seed, t * flickerSpeed) - 0.5f) * 2f * flicker;
        float level = Mathf.Max(0f, Mathf.Lerp(minLevel, maxLevel, pulse) + noise);

        target.GetPropertyBlock(block);
        block.SetColor(GlowColor, baseGlow * level);
        target.SetPropertyBlock(block);

        if (glowLight != null) glowLight.intensity = baseLightIntensity * level;
    }
}
