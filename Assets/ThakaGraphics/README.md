# Thaka Graphics

Very Low, Low, Medium and High presets, picked per machine, with one API for preset, resolution, display mode and FPS limit. Unity 6, URP or Built-in.

Full guide: `Documentation/ThakaGraphics_Guide.html` (**Tools > Thaka Graphics > Open Guide**).

## Setup

1. Import `ThakaGraphics.unitypackage`.
2. **Tools > Thaka Graphics > Graphics Settings Window**: tune the presets if needed, then **Generate presets**.
3. Commit `Assets/ThakaGraphics_Generated/`, `ProjectSettings/QualitySettings.asset`, `ProjectSettings/GraphicsSettings.asset` and `ProjectSettings/ThakaGraphicsPresets.json`.
4. Optional: **Create settings asset** to tune FPS choices, cutoffs and the watcher.
5. Menu: in **Menu UI**, pick your menu's root and press **Add Graphics Menu and find controls**. You can also add `Samples/GraphicsMenu/GraphicsMenu.prefab`, or bind your UI to `GraphicsOptions`.

| Preset | Defaults |
|---|---|
| Very Low | Render scale 0.25, no shadows/HDR/MSAA/post/render features/depth texture, quarter-res textures; runtime: unlit materials, no point/spot lights, sky or fog |
| Low | Render scale 0.7, hard 1024 shadows to 30 m, 2 lights per object, no HDR/MSAA/SSAO, half-res textures, GPU Resident Drawer, Mesh LOD threshold 2; runtime: half the particles, no shadows from objects under 0.5 m |
| Medium | The base level's own values without SSAO, with at most 2 shadow cascades and the GPU Resident Drawer, tunable |
| High | MSAA 4×, 64-bit HDR, 4096 shadows, 4 cascades, 8 lights, 16× aniso, SSAO kept, GPU Resident Drawer, Mesh LOD threshold 0.5 |

Every preset has the same settings in the window. Those include SSAO (off, cheap or unchanged), the GPU Resident Drawer, the Mesh LOD threshold, no shadows from small objects, unlit materials, skybox to solid color, disable render features and disable depth texture. SSAO is on in High only, since its depth-normals pass draws every opaque object again; **Cheap** keeps it for almost nothing (half resolution, after the opaque objects, from depth only).

The GPU Resident Drawer needs Forward+ and makes Generate set **Graphics > BatchRendererGroup Variants** to **Keep All** (Revert puts it back). Builds then compile more shader variants: the first build after it takes longer, later ones reuse the shader cache. The Mesh LOD threshold (Unity 6.2+) only matters for models imported with **Generate Mesh LODs**. **Reset to defaults** restores a preset, and for Medium, **Read from base level** does the same.

## Menu

The `GraphicsMenu` component (**Add Component > Thaka Graphics > Graphics Menu**) links TextMeshPro or uGUI dropdowns and buttons to `GraphicsOptions`. Every field is optional, and without an Apply button each change applies at once. Take your old settings scripts off the linked controls; Menu UI warns about any it finds, since two scripts driving one dropdown fight (an old quality dropdown would set the level from the new preset indexes).

```csharp
using Thaka.Graphics;

dropdown.AddOptions(GraphicsOptions.PresetLabels);   // "Auto (Medium)", "Very Low", "Low", "Medium", "High"
dropdown.SetValueWithoutNotify(GraphicsOptions.PresetIndex);
dropdown.onValueChanged.AddListener(i => GraphicsOptions.PresetIndex = i);

// Same pattern: Resolution…, FullScreenMode…, FpsLimit…
GraphicsOptions.Apply();            // apply + save
GraphicsOptions.DiscardChanges();   // cancel
GraphicsOptions.Changed += Refresh;
```

## Notes

- Remove any other code that sets the quality level, vSync, frame rate or resolution.
- Launchers can pass `--graphics=Auto|VeryLow|Low|Medium|High` (the enum names, any case). It becomes the saved preset; any other value keeps the player's choice.
- VSync is always off. Mobile: Unlimited = screen refresh rate.
- Phones and tablets have their own scales in the settings asset (GPU test 0.03 to 3 passes, memory 2 to 8 GB): their GPUs are far slower than a PC's and share the system memory, so video memory and battery don't count. The values are estimates; each phone's log line (`GPU test N passes`) shows where to set them.
- Regenerate after adding scenes or materials, and after changing preset settings.
- Updating from the three-preset version: Regenerate. The old Low settings become Very Low, and players' saved presets keep their meaning. Cutoffs need 3 values now; the settings asset shows a warning and **Reset to an even split** when they don't match.
- Updating from the four-preset version without SSAO, GPU Resident Drawer, Mesh LOD and small-object shadow settings: Regenerate, then commit `ProjectSettings/GraphicsSettings.asset` too. Saved preset settings keep their values, and the new settings start at their defaults (SSAO only in High, the GPU Resident Drawer on Low, Medium and High). Medium's shadow cascades are only lowered to 2 when Medium is read from the base level again.
- The GPU Resident Drawer skips objects that use a `MaterialPropertyBlock` or a per-object render callback (they draw as before), and does nothing on a renderer that isn't Forward+ (Generate warns). Turn it off on every preset to avoid the longer first build.
- Cutoffs are the hardware scores (0–1) where Low, Medium and High start; below the first is Very Low. Empty = even split (0.25, 0.5, 0.75). The settings asset shows them as one slider per level. Calibrate them with `-graphics-calibrate` builds (see guide).
- In `Thaka.*` namespaces write `UnityEngine.Graphics`.
