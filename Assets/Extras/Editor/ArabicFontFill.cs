using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using ZeroOne.LocalizationKit;

namespace LocalizationExtras.Editor
{
    // Tools > Localization > Fill Arabic Font: Tajawal Bold (your game font's Arabic) holds exactly the letters the
    // sheet's Arabic draws, and stays static. Glyphs a dynamic font adds while the game runs can draw one frame of
    // solid blocks, and in the editor they end up saved in the asset. Letters it lacks (text downloaded from the CDN, an
    // Arabic name) come from a dynamic copy of Tajawal Bold behind it. Run it again whenever the translation changes.
    static class ArabicFontFill
    {
        const string FontPath = "Assets/LocalizationKit/Fonts/Tajawal-Bold SDF.asset";
        const string Always = "٠١٢٣٤٥٦٧٨٩٪،؛؟";

        [MenuItem("Tools/Localization/Fill Arabic Font")]
        static void Fill()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var sheet = LocalizationKitSettings.Instance.Sheet;
            if (!font || !sheet)
            {
                Debug.LogError($"[Arabic font] Needs {FontPath} and the sheet in LocalizationKitSettings.");
                return;
            }

            // The shaped text is what's drawn: joined letters are separate glyphs from the plain ones.
            var letters = new HashSet<char>(Always);
            foreach (StringTable.Row row in StringTable.Parse(sheet.text).Rows)
                foreach (char c in ArabicText.Shape(row.Arabic))
                    if (c >= '؀') letters.Add(c);

            font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            font.ClearFontAssetData(true);
            font.TryAddCharacters(new string(letters.OrderBy(c => c).ToArray()), out string missing);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Arabic font] {font.name}: {font.characterTable.Count} letters" +
                      (string.IsNullOrEmpty(missing) ? "." : $", not in the font: {missing}"));
        }
    }
}
