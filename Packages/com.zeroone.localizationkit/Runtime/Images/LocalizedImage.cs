using UnityEngine;
using UnityEngine.UI;

namespace ZeroOne.LocalizationKit
{
    /// <summary>
    /// Art with words drawn in: shows the Arabic version while the game is in Arabic, the designed sprite otherwise,
    /// and switches when the language changes. Placed by Tools → Localization Kit → Connect Arabic Images, or by hand.
    /// Prefer text-free art with a <see cref="LocalizedLabel"/> on top; use this only where that isn't possible.
    /// </summary>
    /// <remarks>
    /// Only the designed sprite is swapped: if game code puts another sprite on the image, the code owns it and this
    /// component leaves it alone. Arabic art with other proportions is shown with its own proportions (centred in the
    /// same rect) instead of stretched. A material that draws the art itself (a shine shader sampling its own texture)
    /// gets a per-image copy with the Arabic texture in that slot; the shared material asset is never changed.
    /// </remarks>
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    [AddComponentMenu("Localization Kit/Localized Image")]
    public sealed class LocalizedImage : MonoBehaviour
    {
        // Proportions closer than this count as the same (an export may differ by a pixel).
        private const float SameShape = 0.02f;

        [SerializeField] private Sprite arabicSprite;

        private Image _image;
        private Sprite _designed;
        private bool _designedPreserveAspect;
        private Material _designedMaterial;
        private Material _arabicMaterial;   // created on first use, when the material draws the art itself

        public Sprite ArabicSprite
        {
            get => arabicSprite;
            set
            {
                arabicSprite = value;
                Refresh();
            }
        }

        private void Awake()
        {
            _image = GetComponent<Image>();
            _designed = _image.sprite;
            _designedPreserveAspect = _image.preserveAspect;
            _designedMaterial = _image.material == _image.defaultMaterial ? null : _image.material;
        }

        private void OnDestroy()
        {
            if (_arabicMaterial != null) Destroy(_arabicMaterial);
        }

        private void OnEnable()
        {
            GameLanguage.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => GameLanguage.Changed -= Refresh;

        /// <summary>Shows the sprite for the current language. Runs by itself on enable and on a language change.</summary>
        public void Refresh()
        {
            if (_image == null || arabicSprite == null || _designed == null) return;
            bool showsOurs = _image.sprite == _designed || _image.sprite == arabicSprite;
            if (!showsOurs) return;

            bool arabic = GameLanguage.IsArabic;
            _image.sprite = arabic ? arabicSprite : _designed;
            _image.preserveAspect = arabic ? _designedPreserveAspect || !SameProportions(_designed, arabicSprite) : _designedPreserveAspect;

            if (_designedMaterial == null) return;
            if (arabic && _arabicMaterial == null) _arabicMaterial = MaterialWith(_designedMaterial, _designed.texture, arabicSprite.texture);
            if (_arabicMaterial != null) _image.material = arabic ? _arabicMaterial : _designedMaterial;
        }

        // A copy of the material with every texture slot that holds `from` set to `to`; null if none does.
        private static Material MaterialWith(Material material, Texture from, Texture to)
        {
            Material copy = null;
            foreach (string slot in material.GetTexturePropertyNames())
            {
                if (material.GetTexture(slot) != from) continue;
                if (copy == null) copy = new Material(material) { name = material.name + " (Arabic)" };
                copy.SetTexture(slot, to);
            }
            return copy;
        }

        public static bool SameProportions(Sprite a, Sprite b)
        {
            if (a == null || b == null) return true;
            float ra = a.rect.width / a.rect.height, rb = b.rect.width / b.rect.height;
            return Mathf.Abs(ra - rb) / ra <= SameShape;
        }
    }
}
