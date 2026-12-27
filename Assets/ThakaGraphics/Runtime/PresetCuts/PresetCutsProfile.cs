using System;
using System.Collections.Generic;
using UnityEngine;

namespace Thaka.Graphics
{
    // Written by the preset generator into a Resources folder; PresetCuts applies the entry of whichever
    // quality level is active.
    public class PresetCutsProfile : ScriptableObject
    {
        public const string ResourceName = "ThakaGraphicsPresetCuts";

        [Serializable]
        public class MaterialPair
        {
            public Material original;
            public Material cheap;
        }

        [Serializable]
        public class Level
        {
            public string levelName;
            public bool unlitMaterials;
            public bool disablePointAndSpotLights;
            [Range(0.05f, 1f)] public float particleCountScale = 1f;
            public bool skyboxToSolidColor;
            public bool fogOff;
            [Tooltip("Objects smaller than this many meters across stop casting shadows. 0 = off.")]
            [Min(0f)] public float noShadowsBelowSize;

            public bool HasCuts => unlitMaterials || disablePointAndSpotLights || particleCountScale < 1f || skyboxToSolidColor || fogOff || noShadowsBelowSize > 0f;
        }

        // Shared by every level that uses unlit materials.
        public List<MaterialPair> materials = new List<MaterialPair>();
        public List<Level> levels = new List<Level>();
        [Tooltip("How often objects spawned after the level was switched on get the cuts too. 0 = only on scene load and Refresh().")]
        public float rescanSeconds = 1f;

        public Level Find(string levelName) => levels.Find(l => l.levelName == levelName);
    }
}
