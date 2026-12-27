using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Thaka.Graphics
{
    // The cuts a quality level can't hold: unlit materials, no realtime point/spot lights, fewer particles, no skybox
    // or fog, no shadows from small objects. Each preset sets its own; they're applied to scene objects while that preset is active and undone when
    // the player leaves it, so one build serves strong and weak machines. Assets are never touched.
    public static class PresetCuts
    {
        class Change
        {
            public Object target;
            public Action restore;
        }

        static PresetCutsProfile profile;
        static PresetCutsProfile.Level active;
        static readonly Dictionary<Material, Material> cheapByOriginal = new Dictionary<Material, Material>();
        static readonly List<Change> changes = new List<Change>();
        static readonly HashSet<Object> handled = new HashSet<Object>();
        static Scene fogScene;
        static bool turnedFogOff;

        public static bool IsActive => active != null;

        internal static float RescanSeconds => profile != null ? profile.rescanSeconds : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            profile = null;
            active = null;
            cheapByOriginal.Clear();
            changes.Clear();
            handled.Clear();
            turnedFogOff = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void OnGameStart()
        {
            profile = Resources.Load<PresetCutsProfile>(PresetCutsProfile.ResourceName);
            if (profile == null)
                return;
            foreach (var pair in profile.materials)
            {
                if (pair.original != null && pair.cheap != null)
                    cheapByOriginal[pair.original] = pair.cheap;
            }

            // Removed first so a second subscription can't pile up when the editor skips domain reloads.
            QualitySettings.activeQualityLevelChanged -= OnQualityLevelChanged;
            QualitySettings.activeQualityLevelChanged += OnQualityLevelChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
            UpdateActive();
        }

        static void OnQualityLevelChanged(int previous, int current) => UpdateActive();

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Refresh();

        // Without this, an editor that skips domain reloads would keep listening after Play mode and edit the open scenes.
        static void OnQuitting()
        {
            QualitySettings.activeQualityLevelChanged -= OnQualityLevelChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.quitting -= OnQuitting;
        }

        static void UpdateActive()
        {
            if (!Application.isPlaying || profile == null)
                return;
            var level = profile.Find(QualitySettings.names[QualitySettings.GetQualityLevel()]);
            if (level != null && !level.HasCuts)
                level = null;
            if (level == active)
                return;

            // Another preset's cuts come off first, so only the new preset's are left.
            if (active != null)
            {
                PresetCutsHost.Stop();
                RestoreAll();
            }
            active = level;
            if (active != null)
            {
                PresetCutsHost.Begin();
                Refresh();
            }
        }

        // Call after spawning objects to give them the cuts at once instead of at the next rescan.
        public static void Refresh()
        {
            if (!IsActive || !Application.isPlaying)
                return;

            handled.RemoveWhere(o => o == null);
            changes.RemoveAll(c => c.target == null);

            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (handled.Add(renderer))
                {
                    SwapMaterials(renderer);
                    DropSmallShadow(renderer);
                }
            }
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (handled.Add(light) && active.disablePointAndSpotLights)
                    TurnOff(light);
            }
            foreach (var particles in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (handled.Add(particles))
                    LowerParticles(particles);
            }
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (handled.Add(camera) && active.skyboxToSolidColor)
                    DropSkybox(camera);
            }
            if (active.fogOff && RenderSettings.fog)
            {
                RenderSettings.fog = false;
                fogScene = SceneManager.GetActiveScene();
                turnedFogOff = true;
            }
        }

        static void SwapMaterials(Renderer renderer)
        {
            if (!active.unlitMaterials)
                return;
            var original = renderer.sharedMaterials;
            Material[] written = null;
            for (int i = 0; i < original.Length; i++)
            {
                if (original[i] != null && cheapByOriginal.TryGetValue(original[i], out var cheap))
                {
                    written ??= (Material[])original.Clone();
                    written[i] = cheap;
                }
            }
            if (written == null)
                return;

            renderer.sharedMaterials = written;
            Remember(renderer, () =>
            {
                // Slots the game changed in the meantime keep the game's material.
                var now = renderer.sharedMaterials;
                bool restored = false;
                for (int i = 0; i < Mathf.Min(now.Length, written.Length); i++)
                {
                    if (now[i] == written[i])
                    {
                        now[i] = original[i];
                        restored = true;
                    }
                }
                if (restored)
                    renderer.sharedMaterials = now;
            });
        }

        static void DropSmallShadow(Renderer renderer)
        {
            var mode = renderer.shadowCastingMode;
            if (active.noShadowsBelowSize <= 0f || mode == ShadowCastingMode.Off || mode == ShadowCastingMode.ShadowsOnly)
                return;
            // Local bounds, because a disabled renderer's world bounds are empty.
            float size = Vector3.Scale(renderer.localBounds.size, renderer.transform.lossyScale).magnitude;
            if (size >= active.noShadowsBelowSize)
                return;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Remember(renderer, () =>
            {
                if (renderer.shadowCastingMode == ShadowCastingMode.Off)
                    renderer.shadowCastingMode = mode;
            });
        }

        static void TurnOff(Light light)
        {
            bool realtime = !light.bakingOutput.isBaked || light.bakingOutput.lightmapBakeType != LightmapBakeType.Baked;
            if (!light.enabled || !realtime || (light.type != LightType.Point && light.type != LightType.Spot))
                return;
            light.enabled = false;
            Remember(light, () =>
            {
                if (!light.enabled)
                    light.enabled = true;
            });
        }

        static void LowerParticles(ParticleSystem particles)
        {
            var main = particles.main;
            int original = main.maxParticles;
            int lowered = Mathf.Max(1, Mathf.RoundToInt(original * active.particleCountScale));
            if (lowered >= original)
                return;
            main.maxParticles = lowered;
            Remember(particles, () =>
            {
                var m = particles.main;
                if (m.maxParticles == lowered)
                    m.maxParticles = original;
            });
        }

        static void DropSkybox(Camera camera)
        {
            if (camera.clearFlags != CameraClearFlags.Skybox)
                return;
            camera.clearFlags = CameraClearFlags.SolidColor;
            Remember(camera, () =>
            {
                if (camera.clearFlags == CameraClearFlags.SolidColor)
                    camera.clearFlags = CameraClearFlags.Skybox;
            });
        }

        static void Remember(Object target, Action restore) => changes.Add(new Change { target = target, restore = restore });

        static void RestoreAll()
        {
            for (int i = changes.Count - 1; i >= 0; i--)
            {
                if (changes[i].target != null)
                    changes[i].restore();
            }
            changes.Clear();
            handled.Clear();

            if (turnedFogOff && SceneManager.GetActiveScene() == fogScene && !RenderSettings.fog)
                RenderSettings.fog = true;
            turnedFogOff = false;
        }
    }
}
