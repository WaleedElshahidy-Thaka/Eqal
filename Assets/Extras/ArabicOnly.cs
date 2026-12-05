using UnityEngine;
using UnityEngine.UI;
using ZeroOne.LocalizationKit;

namespace LocalizationExtras
{
    // Drawn only in Arabic: the Arabic words over art whose English words are part of the designer's image. In Arabic
    // that art swaps to a text-free copy (LocalizedImage), so the English layout stays exactly as designed.
    [RequireComponent(typeof(Graphic))]
    public class ArabicOnly : MonoBehaviour
    {
        void OnEnable()
        {
            GameLanguage.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => GameLanguage.Changed -= Refresh;

        void Refresh() => GetComponent<Graphic>().enabled = GameLanguage.IsArabic;
    }
}
