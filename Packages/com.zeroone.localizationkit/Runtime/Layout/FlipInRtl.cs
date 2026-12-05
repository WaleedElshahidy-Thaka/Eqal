using UnityEngine;
using UnityEngine.UI;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Flips directional art (arrows, "back" icons, frames with a pointed side) in a mirrored screen. Art is otherwise
    /// never flipped. Works only under an <see cref="RtlMirror"/>.
    /// <see cref="Mode.Image"/>: only this object's own drawing flips; children (labels) and the click area are
    /// untouched. Needs a Graphic (Image, RawImage) on the same object.
    /// <see cref="Mode.WholeObject"/>: scale x = -1, so the object and everything drawn on it turn together (icon back
    /// buttons: arrow, frame and highlight). Never on an object with text inside: the text would read backwards.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Localization Kit/Flip In RTL")]
    public sealed class FlipInRtl : BaseMeshEffect
    {
        public enum Mode
        {
            Image,
            WholeObject,
        }

        [SerializeField] private Mode mode = Mode.Image;

        // Serialized so a copy made with Instantiate keeps the flip (see RtlMirrorState). Always false in a scene.
        [SerializeField, HideInInspector] private bool flipped;

        public bool Flipped => flipped;

        public Mode FlipMode
        {
            get => mode;
            set => mode = value;
        }

        /// <summary>Called by <see cref="RtlMirror"/>; its own inverse.</summary>
        public void Toggle()
        {
            flipped = !flipped;
            if (mode == Mode.WholeObject)
            {
                Vector3 scale = transform.localScale;
                scale.x = -scale.x;
                transform.localScale = scale;
                // Scale turns the rect around its pivot. Mirroring the pivot too keeps the drawn rect where it was,
                // whatever the pivot (a corner pivot would otherwise jump by the button's width).
                if (transform is RectTransform rect) rect.pivot = new Vector2(1f - rect.pivot.x, rect.pivot.y);
            }
            else if (graphic != null)
            {
                graphic.SetVerticesDirty();
            }
        }

        // Mirrors the vertices inside the rect: the sprite draws flipped in the same place. UI shaders don't cull,
        // so the reversed triangle winding doesn't matter.
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!flipped || mode != Mode.Image || !IsActive()) return;

            Rect rect = graphic.rectTransform.rect;
            float sum = rect.xMin + rect.xMax;
            UIVertex vertex = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                vertex.position.x = sum - vertex.position.x;
                vh.SetUIVertex(vertex, i);
            }
        }
    }
}
