using System;
using System.Collections.Generic;
using UnityEngine;

namespace Thaka.Graphics.Editor
{
    // Kept next to the generated assets: the quality settings as they were before Generate, so Revert can put them back.
    public class PresetRecord : ScriptableObject
    {
        public string generatedAt;
        public string baseLevel;
        public string configJson;
        public List<SavedProperty> qualitySettings = new List<SavedProperty>();
    }

    [Serializable]
    public class SavedProperty
    {
        public string path;
        public string value;
    }
}
