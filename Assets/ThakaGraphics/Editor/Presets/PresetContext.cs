using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Thaka.Graphics.Editor
{
    class PresetContext
    {
        readonly HashSet<string> warned = new HashSet<string>();

        public PresetContext(PresetGeneratorConfig config) => Config = config;

        public PresetGeneratorConfig Config { get; }

        public string NewAssetPath(string fileName) =>
            AssetDatabase.GenerateUniqueAssetPath($"{PresetGenerator.GeneratedFolder}/{fileName}");

        public void WarnMissing(Object obj, string path)
        {
            string key = obj.GetType().Name + "." + path;
            if (warned.Add(key))
                Debug.LogWarning($"[Thaka Graphics] {obj.GetType().Name} has no '{path}'; skipped.");
        }
    }
}
