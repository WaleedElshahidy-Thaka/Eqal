#if !EQAL_AS_PACKAGE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Thaka.Eqal.EditorTools
{
    // Makes com.thaka.eqal, the package the ZER01 Android app installs, out of this project: a copy of exactly what the
    // build list's scenes, the networked prefabs and the runtime scripts use. The project itself is not touched.
    //
    // The app has other games in it, some with copies of the same art and scripts, and Unity allows an id (GUID) only
    // once per project. So every file gets a new id in the copy, always the same one, and every reference follows.
    // Files under SharedRoots stay out: the app has its own copy with the same ids.
    static class EqalPackageBuilder
    {
        const string Output = "Builds/com.thaka.eqal";
        const string AssemblyName = "Thaka.Eqal";

        static readonly string[] SharedRoots =
        {
            "Assets/Photon/", "Assets/ThakaGraphics/", "Assets/TextMesh Pro/", "Assets/Gabriel Pereira/",
        };
        static readonly string[] ScriptRoots = { "Assets/_DEV", "Assets/Extras" };
        // Under a shared root, yet this game's own: the App ID.
        const string PhotonSettings = "Assets/Photon/Fusion/Resources/PhotonAppSettings.asset";

        static readonly string[] CopiedAsIs =
        {
            ".cs", ".shader", ".hlsl", ".cginc", ".compute", ".txt", ".csv", ".png", ".jpg", ".jpeg", ".tga", ".psd", ".tif",
            ".tiff", ".exr", ".hdr", ".fbx", ".obj", ".wav", ".mp3", ".ogg", ".ttf", ".otf", ".inputactions",
        };

        [MenuItem("Tools/Glowtag/Build Android App Package")]
        public static void Build()
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (!scenes.Select(Path.GetFileNameWithoutExtension).SequenceEqual(EqalGame.SceneNames))
                throw new Exception("The build list's enabled scenes and EqalGame.SceneNames differ.");
            string[] prefabs = AssetDatabase.FindAssets("l:FusionPrefab t:Prefab", new[] { "Assets/_DEV" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            var roots = scenes
                .Concat(prefabs)
                .Concat(AssetDatabase.FindAssets("t:MonoScript", ScriptRoots).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(path => path.EndsWith(".cs") && !path.Contains("/Editor/")))
                .Append("Assets/_DEV/Game/Editor/Package/EqalAddressablesSetup.cs");
            string[] files = AssetDatabase.GetDependencies(roots.Distinct().ToArray(), true)
                .Where(path => path.StartsWith("Assets/") && (path == PhotonSettings || !SharedRoots.Any(path.StartsWith)))
                .OrderBy(path => path, StringComparer.Ordinal).ToArray();

            string editorOnly = files.FirstOrDefault(file => file.Contains("/Editor/") && !file.EndsWith("/EqalAddressablesSetup.cs"));
            if (editorOnly != null) throw new Exception($"The game uses a file from an Editor folder, which no build includes: {editorOnly}");

            if (Directory.Exists(Output)) Directory.Delete(Output, true);
            var newIds = new Dictionary<string, string>();
            foreach (string file in files) Remember(file, newIds);
            var folders = new HashSet<string>();
            foreach (string file in files)
                for (string folder = Parent(file); folder != "Assets"; folder = Parent(folder))
                    if (folders.Add(folder)) Remember(folder, newIds);

            var binaryIds = newIds.ToDictionary(pair => BitConverter.ToString(Packed(pair.Key)), pair => Packed(pair.Value));
            foreach (string folder in folders)
            {
                Directory.CreateDirectory(Target(folder));
                CopyText(folder + ".meta", Target(folder) + ".meta", newIds);
            }
            foreach (string file in files)
            {
                CopyText(file + ".meta", Target(file) + ".meta", newIds);
                Copy(file, Target(file), newIds, binaryIds);
            }
            CheckPrefabOrder(prefabs);
            WriteManifests();

            long size = files.Sum(file => new FileInfo(file).Length);
            Debug.Log($"[EQAL package] {EqalGame.Version}: {files.Length} files, {size / 1000000} MB, in {Path.GetFullPath(Output)}");
        }

        static string Parent(string path) => path.Substring(0, path.LastIndexOf('/'));

        // Resources folders would land in the app itself instead of the game's asset pack.
        static string Target(string path) =>
            Output + "/" + string.Join("/", path.Substring("Assets/".Length).Split('/').Select(part => part == "Resources" ? "Loaded" : part));

        static void Remember(string path, Dictionary<string, string> newIds)
        {
            string id = AssetDatabase.AssetPathToGUID(path);
            using var md5 = MD5.Create();
            byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes("com.thaka.eqal:" + id));
            newIds[id] = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        static void Copy(string from, string to, Dictionary<string, string> newIds, Dictionary<string, byte[]> binaryIds)
        {
            string extension = Path.GetExtension(from).ToLowerInvariant();
            if (CopiedAsIs.Contains(extension)) { File.Copy(from, to); return; }
            byte[] bytes = File.ReadAllBytes(from);
            if (bytes.Length == 0 || bytes[0] == '%' || bytes[0] == '{') CopyText(from, to, newIds);
            else CopyBinary(bytes, to, binaryIds);
        }

        static void CopyText(string from, string to, Dictionary<string, string> newIds)
        {
            string text = File.ReadAllText(from);
            text = Regex.Replace(text, "(?<![0-9a-f])[0-9a-f]{32}(?![0-9a-f])", id => newIds.TryGetValue(id.Value, out string newId) ? newId : id.Value);
            // Button events and class names say which assembly a script is in.
            text = Regex.Replace(text, "Assembly-CSharp(?!-)", AssemblyName);
            // The app has its own default Photon settings, and Fusion's editor tools stop when they find two.
            text = Regex.Replace(text, "labels:\\r?\\n- FusionDefaultGlobal\\r?\\n", "");
            // The app's build drops the shader versions instanced terrain needs, which made the ground invisible on phones.
            if (from.EndsWith(".unity")) text = text.Replace("m_DrawInstanced: 1", "m_DrawInstanced: 0");
            File.WriteAllText(to, text, new UTF8Encoding(false));
        }

        // Unity's binary assets (lighting, terrain, navigation) list the files they use at the start, before the data.
        static void CopyBinary(byte[] bytes, string to, Dictionary<string, byte[]> binaryIds)
        {
            int listEnd = 64 + (bytes[20] << 24 | bytes[21] << 16 | bytes[22] << 8 | bytes[23]);
            if (listEnd <= 64 || listEnd > bytes.Length) throw new InvalidDataException($"Not a Unity binary asset: {to}");
            for (int i = 0; i + 16 <= listEnd; i++)
                if (binaryIds.TryGetValue(BitConverter.ToString(bytes, i, 16), out byte[] newId))
                {
                    Buffer.BlockCopy(newId, 0, bytes, i, 16);
                    i += 15;
                }
            File.WriteAllBytes(to, bytes);
        }

        // An id as Unity stores it in binary files: each byte's two hex digits swapped.
        static byte[] Packed(string id)
        {
            var bytes = new byte[16];
            for (int i = 0; i < 16; i++) bytes[i] = Convert.ToByte($"{id[i * 2 + 1]}{id[i * 2]}", 16);
            return bytes;
        }

        // Fusion numbers the networked prefabs by the order of their paths, and that number is what players send each
        // other: phones and computers only share a match when both have the same order.
        static void CheckPrefabOrder(string[] prefabs)
        {
            var here = prefabs.OrderBy(path => path, StringComparer.Ordinal);
            var there = prefabs.OrderBy(Target, StringComparer.Ordinal);
            if (!here.SequenceEqual(there)) throw new Exception("The networked prefabs have another order in the package than here.");
        }

        static void WriteManifests()
        {
            Write("package.json", @"{
  ""name"": ""com.thaka.eqal"",
  ""version"": """ + EqalGame.Version + @""",
  ""displayName"": ""EQAL"",
  ""description"": ""EQAL (Glow Tag): six robots, one crown. Installed into the ZER01 Android app by thaka-android. Built from the EQAL project with Tools > Glowtag > Build Android App Package; do not edit here. Needs Photon Fusion 2.1.2, Thaka Graphics, Events 2.0 and TextMesh Pro's essentials in the app's project."",
  ""unity"": ""6000.3"",
  ""dependencies"": {
    ""com.unity.addressables"": ""5.0.0"",
    ""com.unity.ai.navigation"": ""2.0.9"",
    ""com.unity.inputsystem"": ""1.18.0"",
    ""com.unity.nuget.newtonsoft-json"": ""3.2.2"",
    ""com.unity.probuilder"": ""6.0.8"",
    ""com.unity.render-pipelines.universal"": ""17.3.0"",
    ""com.unity.splines"": ""2.8.2"",
    ""com.unity.ugui"": ""2.0.0""
  }
}
");
            Write(AssemblyName + ".asmdef", Assembly(AssemblyName, "\"\"", true,
                "Fusion.Unity", "Fusion.Addons.Physics", "Photon.Realtime", "Thaka.Graphics", "Events2.0ForUnity",
                "ZeroOne.LocalizationKit", "Unity.InputSystem", "Unity.AI.Navigation", "Unity.TextMeshPro", "UnityEngine.UI",
                "Unity.RenderPipelines.Core.Runtime", "Unity.RenderPipelines.Universal.Runtime"));
            Write("_DEV/Game/Editor/" + AssemblyName + ".Editor.asmdef", Assembly(AssemblyName + ".Editor", "\"Editor\"", false,
                AssemblyName, "Unity.Addressables", "Unity.Addressables.Editor"));
        }

        static string Assembly(string name, string platform, bool unsafeCode, params string[] references) => @"{
    ""name"": """ + name + @""",
    ""references"": [
        " + string.Join(",\n        ", references.Select(reference => "\"" + reference + "\"")) + @"
    ],
    ""includePlatforms"": [" + (platform == "\"\"" ? "" : platform) + @"],
    ""allowUnsafeCode"": " + (unsafeCode ? "true" : "false") + @",
    ""autoReferenced"": false,
    ""versionDefines"": [
        { ""name"": ""com.thaka.eqal"", ""expression"": """", ""define"": ""EQAL_AS_PACKAGE"" }
    ]
}
";

        static void Write(string file, string content)
        {
            File.WriteAllText(Output + "/" + file, content.Replace("\r\n", "\n"), new UTF8Encoding(false));
            using var md5 = MD5.Create();
            string id = BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes("com.thaka.eqal/" + file))).Replace("-", "").ToLowerInvariant();
            File.WriteAllText(Output + "/" + file + ".meta", $"fileFormatVersion: 2\nguid: {id}\n", new UTF8Encoding(false));
        }
    }
}
#endif
