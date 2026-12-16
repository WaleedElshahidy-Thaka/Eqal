using UnityEngine;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Keeps part of a mirrored screen in its English layout. Write why in <see cref="Reason"/>, so nobody "fixes" it.
    /// <see cref="Keep.Children"/>: this object still moves to its mirrored place, but everything inside it keeps the
    /// English arrangement (a price with its coin icon, a code editor's toolbar).
    /// <see cref="Keep.Everything"/>: this object and everything inside it stay exactly as in English (media controls,
    /// a clock, a map).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Localization Kit/Keep Left To Right")]
    public sealed class KeepLeftToRight : MonoBehaviour
    {
        public enum Keep
        {
            Children,
            Everything,
        }

        [SerializeField] private Keep keep = Keep.Children;
        [SerializeField, TextArea] private string reason = "";

        public Keep Mode
        {
            get => keep;
            set => keep = value;
        }

        public string Reason => reason;
    }
}
