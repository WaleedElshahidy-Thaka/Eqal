using System.Collections.Generic;
using TMPro;
using UnityEngine;
using LocalizationExtras;
using ZeroOne.LocalizationKit;

namespace LocalizationExtras
{
    // Shows the English choices another script puts in a dropdown (a package's own script) in the player's
    // language, through sheet rows with keyPrefix. Only what's drawn changes, never the dropdown's options: such a script
    // usually compares the options with its own labels and would refill them in English.
    [RequireComponent(typeof(TMP_Dropdown))]
    public class TranslatedDropdown : MonoBehaviour
    {
        public string keyPrefix = "graphics_";

        readonly List<TMP_Text> labels = new();
        readonly Dictionary<TMP_Text, string> written = new();
        readonly List<TMP_Text> destroyed = new();

        void OnEnable()
        {
            GameLanguage.Changed += Forget;
            RemoteStrings.Applied += Forget;
        }

        void OnDisable()
        {
            GameLanguage.Changed -= Forget;
            RemoteStrings.Applied -= Forget;
        }

        // Labels hold the old language's (or old sheet's) text: the dropdown writes its English again (and the open
        // list closes), since shaping text that is already shaped would scramble it.
        void Forget()
        {
            written.Clear();
            var dropdown = GetComponent<TMP_Dropdown>();
            dropdown.Hide();
            dropdown.RefreshShownValue();
        }

        // After the dropdown has written its caption or opened its list this frame, before anything is drawn.
        void LateUpdate()
        {
            GetComponentsInChildren(false, labels);
            foreach (var label in labels)
            {
                if (written.TryGetValue(label, out string text) && text == label.text) continue;
                ArabicText.Set(label, EnglishText.Translate(label.text, keyPrefix));
                written[label] = label.text;
            }
            // The list's items are destroyed each time it closes.
            if (written.Count > labels.Count)
            {
                destroyed.Clear();
                foreach (var label in written.Keys) if (!label) destroyed.Add(label);
                foreach (var label in destroyed) written.Remove(label);
            }
        }
    }
}
