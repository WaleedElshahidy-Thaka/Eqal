using System;
using UnityEngine;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// What <see cref="RtlMirror"/> has mirrored on this object. Kept on the object itself, so a copy made with
    /// Instantiate knows it is already mirrored and isn't mirrored twice. Added in Play mode only; never saved.
    /// </summary>
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class RtlMirrorState : MonoBehaviour
    {
        [Flags]
        public enum Parts
        {
            None = 0,
            Rect = 1,       // anchors, pivot, position, tilt
            Settings = 2,   // layout group, text alignment, slider, fill, FlipInRtl
        }

        [SerializeField] private Parts mirrored;

        public Parts Mirrored
        {
            get => mirrored;
            set => mirrored = value;
        }

        internal static RtlMirrorState Of(GameObject go)
        {
            if (go.TryGetComponent(out RtlMirrorState state)) return state;
            state = go.AddComponent<RtlMirrorState>();
            state.hideFlags = HideFlags.HideInInspector | HideFlags.DontSaveInEditor;
            return state;
        }
    }
}
