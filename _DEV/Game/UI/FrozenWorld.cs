using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// Host migration mid-match: the old runner's objects are destroyed when it shuts down, and the
// restored ones only arrive once the new host is up. Without this, the arena would empty for those
// seconds. Instead a still copy of everything networked that was on screen - cars in their pose of
// the moment, the crown, crates, oil, power-up effects, live particles, name tags - stays exactly as
// it was on the last frame, so it reads as the game pausing (HostLeftOverlay greys it and stops time).
//
// The copy is rebuilt from what renders only - meshes (skinned ones baked in their current pose),
// particle/trail/line effects and world-space UI - with no gameplay scripts, physics, colliders or
// sound. (The cars can't simply be cloned and stripped: PlayerMovement and PlayerMatchState each
// require the other, so Unity won't remove either.) It is swapped for the real restored objects as
// soon as those exist.
public static class FrozenWorld
{
    static GameObject root;
    static readonly List<Object> owned = new List<Object>();          // meshes/materials made here
    static readonly List<NetworkObject> sources = new List<NetworkObject>();
    static readonly List<Transform> copiedWhole = new List<Transform>();
    static readonly HashSet<Renderer> farLods = new HashSet<Renderer>();
    // The live objects' own renderers and canvases, switched off while the copy stands in for
    // them (a client still predicts its own car while the host is silent). Switched back on by
    // Clear - which matters only when the host turns out not to have left after all.
    static readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    static readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    static readonly List<GameObject> targets = new List<GameObject>();

    public static bool IsShown => root != null;

    // Call while the old runner's objects still exist (before Shutdown).
    public static void Capture(NetworkRunner runner)
    {
        Clear();
        if (runner == null) return;

        sources.Clear();
        runner.GetAllNetworkObjects(sources);
        targets.Clear();
        for (int i = 0; i < sources.Count; i++)
        {
            var source = sources[i];
            if (source != null && source.gameObject.activeInHierarchy && !IsNested(source))
                targets.Add(source.gameObject);
        }
        sources.Clear();

        CaptureObjects(targets);
        targets.Clear();
    }

    // Freezes a copy of these objects (also usable on its own, e.g. to try it in the editor).
    public static void CaptureObjects(List<GameObject> objects)
    {
        Clear();

        root = new GameObject("FrozenWorld (host migration)");

        // Whole-subtree copies (effects, name tags) are made under an inactive parent, so none of
        // their scripts ever wakes up before being stripped.
        var staging = new GameObject("staging");
        staging.SetActive(false);
        staging.transform.SetParent(root.transform, false);

        for (int i = 0; i < objects.Count; i++)
        {
            var source = objects[i];
            if (source == null) continue;

            try
            {
                var into = new GameObject(source.name + " (frozen)").transform;
                into.SetParent(root.transform, false);
                CopyVisuals(source, into, staging.transform);
                HideLive(source);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[FrozenWorld] Could not freeze {source.name}: {e.Message}");
            }
        }

        Object.Destroy(staging);
    }

    public static void Clear()
    {
        if (root != null) Object.Destroy(root);
        root = null;

        for (int i = 0; i < hiddenRenderers.Count; i++)
            if (hiddenRenderers[i] != null) hiddenRenderers[i].enabled = true;
        for (int i = 0; i < hiddenCanvases.Count; i++)
            if (hiddenCanvases[i] != null) hiddenCanvases[i].enabled = true;
        hiddenRenderers.Clear();
        hiddenCanvases.Clear();
        for (int i = 0; i < owned.Count; i++)
            if (owned[i] != null) Object.Destroy(owned[i]);
        owned.Clear();
    }

    static void HideLive(GameObject source)
    {
        foreach (var renderer in source.GetComponentsInChildren<Renderer>())
            if (renderer.enabled) { renderer.enabled = false; hiddenRenderers.Add(renderer); }
        foreach (var canvas in source.GetComponentsInChildren<Canvas>())
            if (canvas.enabled) { canvas.enabled = false; hiddenCanvases.Add(canvas); }
    }

    // A NetworkObject inside another one is copied along with its parent.
    static bool IsNested(NetworkObject networkObject)
    {
        var parent = networkObject.transform.parent;
        return parent != null && parent.GetComponentInParent<NetworkObject>(true) != null;
    }

    // ─── Copying what renders ───────────────────────────────────────────

    static void CopyVisuals(GameObject source, Transform into, Transform staging)
    {
        copiedWhole.Clear();

        // Only the nearest LOD level: the others would all draw on top of each other.
        farLods.Clear();
        foreach (var group in source.GetComponentsInChildren<LODGroup>())
        {
            var lods = group.GetLODs();
            for (int l = 1; l < lods.Length; l++)
                foreach (var r in lods[l].renderers)
                    if (r != null) farLods.Add(r);
            if (lods.Length > 0)
                foreach (var r in lods[0].renderers)
                    if (r != null) farLods.Remove(r); // shared with LOD 0: keep
        }

        // World-space UI (name tags): the whole canvas, UI scripts only.
        foreach (var canvas in source.GetComponentsInChildren<Canvas>())
            if (canvas.enabled && canvas.isRootCanvas)
                CopyWhole(canvas.gameObject, into, staging);

        // Particle effects: the top-most system with its sub-systems, then the live particles.
        foreach (var particles in source.GetComponentsInChildren<ParticleSystem>())
        {
            if (UnderCopied(particles.transform)) continue;
            var parent = particles.transform.parent;
            if (parent != null && parent.GetComponentInParent<ParticleSystem>() != null) continue;
            var copy = CopyWhole(particles.gameObject, into, staging);
            if (copy != null) CopyParticles(particles.gameObject, copy);
        }

        foreach (var renderer in source.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || farLods.Contains(renderer) || UnderCopied(renderer.transform)) continue;

            switch (renderer)
            {
                case SkinnedMeshRenderer skinned:
                    // Baked in the pose it has right now, in the renderer's own space with scale.
                    var baked = new Mesh { name = skinned.name + " (frozen pose)" };
                    skinned.BakeMesh(baked, true);
                    owned.Add(baked);
                    AddMesh(renderer, baked, into, withScale: false);
                    break;

                case MeshRenderer _:
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) break;
                    var mesh = filter.sharedMesh;
                    // TextMeshPro owns its generated mesh and destroys it with the object: copy it.
                    if (renderer.GetComponent<TMP_Text>() != null) { mesh = Object.Instantiate(mesh); owned.Add(mesh); }
                    AddMesh(renderer, mesh, into, withScale: true);
                    break;

                default:
                    // Trails, lines, sprites, VFX: the object itself, stripped.
                    var copy = CopyWhole(renderer.gameObject, into, staging);
                    if (copy != null) CopyTrails(renderer.gameObject, copy);
                    break;
            }
        }
    }

    static bool UnderCopied(Transform t)
    {
        for (int i = 0; i < copiedWhole.Count; i++)
            if (t.IsChildOf(copiedWhole[i])) return true;
        return false;
    }

    static void AddMesh(Renderer source, Mesh mesh, Transform into, bool withScale)
    {
        var t = source.transform;
        var go = new GameObject(source.name) { layer = source.gameObject.layer };
        go.transform.SetParent(into, false);
        go.transform.SetPositionAndRotation(t.position, t.rotation);
        go.transform.localScale = withScale ? t.lossyScale : Vector3.one;

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = SafeMaterials(source.sharedMaterials);
        renderer.shadowCastingMode = source.shadowCastingMode;
        renderer.receiveShadows = source.receiveShadows;
        renderer.renderingLayerMask = source.renderingLayerMask;
        CopyPropertyBlocks(source, renderer);
    }

    // Seat colours and glows are set through property blocks: carry them over.
    static void CopyPropertyBlocks(Renderer from, Renderer to)
    {
        var block = new MaterialPropertyBlock();
        if (from.HasPropertyBlock())
        {
            from.GetPropertyBlock(block);
            to.SetPropertyBlock(block);
        }
        int count = from.sharedMaterials.Length;
        for (int i = 0; i < count; i++)
        {
            block.Clear();
            from.GetPropertyBlock(block, i);
            if (!block.isEmpty) to.SetPropertyBlock(block, i);
        }
    }

    // A material made at runtime with renderer.material ("... (Instance)") is destroyed by its
    // effect script along with the object: keep a copy of our own.
    static Material[] SafeMaterials(Material[] materials)
    {
        var result = new Material[materials.Length];
        for (int i = 0; i < materials.Length; i++)
        {
            var material = materials[i];
            if (material != null && material.name.EndsWith("(Instance)"))
            {
                material = new Material(material);
                owned.Add(material);
            }
            result[i] = material;
        }
        return result;
    }

    // Copies one object with its children, without any gameplay script, physics or sound.
    static GameObject CopyWhole(GameObject source, Transform into, Transform staging)
    {
        var t = source.transform;
        var copy = Object.Instantiate(source, t.position, t.rotation, staging);
        copy.name = source.name;
        copy.transform.localScale = t.lossyScale;

        for (int pass = 0; pass < 4; pass++)
        {
            bool anyLeft = false;
            var scripts = copy.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = scripts.Length - 1; i >= 0; i--)
            {
                var script = scripts[i];
                if (script == null || script is UIBehaviour) continue; // UI only draws
                Object.DestroyImmediate(script);
                if (script != null) anyLeft = true;
            }
            if (!anyLeft) break;
        }
        foreach (var component in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (component is UIBehaviour) continue;
            // Couldn't be removed (required by another script): give up on this piece.
            Object.DestroyImmediate(copy);
            return null;
        }

        DestroyAll<Joint>(copy);
        DestroyAll<Rigidbody>(copy);
        DestroyAll<Collider>(copy);
        DestroyAll<AudioSource>(copy);
        foreach (var animator in copy.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        foreach (var particles in copy.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = particles.main;
            main.playOnAwake = false;
            var emission = particles.emission;
            emission.enabled = false;
        }
        foreach (var trail in copy.GetComponentsInChildren<TrailRenderer>(true)) trail.emitting = false;

        // Runtime material instances and property blocks, as for meshes.
        var fromRenderers = source.GetComponentsInChildren<Renderer>(true);
        var toRenderers = copy.GetComponentsInChildren<Renderer>(true);
        if (fromRenderers.Length == toRenderers.Length)
        {
            for (int i = 0; i < toRenderers.Length; i++)
            {
                toRenderers[i].sharedMaterials = SafeMaterials(fromRenderers[i].sharedMaterials);
                CopyPropertyBlocks(fromRenderers[i], toRenderers[i]);
            }
        }

        copy.transform.SetParent(into, true); // now active
        copiedWhole.Add(source.transform);
        return copy;
    }

    static void DestroyAll<T>(GameObject go) where T : Component
    {
        foreach (var component in go.GetComponentsInChildren<T>(true))
            if (component != null) Object.DestroyImmediate(component);
    }

    // Particles and trail points aren't part of Instantiate: copy the live ones over and hold them.
    // Both lists come from the same hierarchy in the same order, so index i is the same effect.
    static void CopyParticles(GameObject source, GameObject copy)
    {
        var from = source.GetComponentsInChildren<ParticleSystem>(true);
        var to = copy.GetComponentsInChildren<ParticleSystem>(true);
        if (from.Length != to.Length) return;

        for (int i = 0; i < from.Length; i++)
        {
            int count = from[i].particleCount;
            if (count == 0) continue;
            var buffer = new ParticleSystem.Particle[count];
            count = from[i].GetParticles(buffer);
            to[i].Play(false);
            to[i].SetParticles(buffer, count);
            to[i].Pause(false);
        }
    }

    static void CopyTrails(GameObject source, GameObject copy)
    {
        var from = source.GetComponentsInChildren<TrailRenderer>(true);
        var to = copy.GetComponentsInChildren<TrailRenderer>(true);
        if (from.Length != to.Length) return;

        for (int i = 0; i < from.Length; i++)
        {
            int count = from[i].positionCount;
            if (count == 0) continue;
            var points = new Vector3[count];
            from[i].GetPositions(points);
            to[i].Clear();
            to[i].AddPositions(points);
        }
    }
}
