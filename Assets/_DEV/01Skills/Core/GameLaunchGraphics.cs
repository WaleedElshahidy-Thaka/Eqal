// Applies the graphics level chosen in 01 Skills (--graphics=VeryLow|Low|Medium|High|Auto). Part of the Glow Tag kit.
// Add this file only AFTER importing ThakaGraphics_v2.unitypackage and pressing Generate presets: it needs Thaka.Graphics.
//
// Without --graphics (an older 01 Skills, or the Editor) the player's own saved choice in Glow Tag stays.
// Glow Tag's own graphics menu (GraphicsMenu from the package) still works; 01 Skills' choice wins at the next start.
using System;
using Thaka.Graphics;
using UnityEngine;

public static class GameLaunchGraphics
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
        if (!TryParse(LaunchArgs.Get("graphics", ""), out GraphicsPreset preset)) return;
        GraphicsOptions.Preset = preset;
        GraphicsOptions.Apply();   // applies and saves, so Glow Tag's own menu shows the same level
    }

    /// <summary>Only the code names: Auto, VeryLow, Low, Medium, High (any case). Anything else is ignored.</summary>
    public static bool TryParse(string value, out GraphicsPreset preset)
    {
        preset = GraphicsPreset.Auto;
        if (string.IsNullOrWhiteSpace(value)) return false;
        foreach (GraphicsPreset p in Enum.GetValues(typeof(GraphicsPreset)))
            if (string.Equals(p.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase)) { preset = p; return true; }
        return false;
    }
}
