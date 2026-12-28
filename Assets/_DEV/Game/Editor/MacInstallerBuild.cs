using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Game > Build Mac Installer: builds GlowTag.app and packs it into Builds/Mac/GlowTag-Installer.pkg.
// Run it on a Mac (steps in Tools/Mac/README.md). The settings below are changed for the build only and then put back.
static class MacInstallerBuild
{
    const string AppPath = "Builds/Mac/GlowTag.app";
    const string InstallerPath = "Builds/Mac/GlowTag-Installer.pkg";
    const string PackScript = "Tools/Mac/make-installer.sh";
    const string BundleId = "com.Thaka.GlowTag"; // the project still has Unity's template id for desktop

    // Every extra level adds hours of shader compiling. To ship more, add "High" or "Very Low".
    static readonly string[] QualityLevels = { "Low", "Medium" };

    [MenuItem("Game/Build Mac Installer")]
    static void FromMenu()
    {
        string problem = FindProblem();
        if (problem != null) { EditorUtility.DisplayDialog("Build Mac Installer", problem, "OK"); return; }
        if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        try
        {
            BuildApp();
            Pack();
            EditorUtility.RevealInFinder(InstallerPath);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Build Mac Installer", e.Message, "OK");
        }
    }

    // Checked first, so a missing tool shows up now and not after hours of shader compiling.
    static string FindProblem()
    {
        if (Application.platform != RuntimePlatform.OSXEditor)
            return "The installer can only be built on a Mac.";
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneOSX)
            return "Open File > Build Profiles, choose macOS, click Switch Platform, then try again.";
        // Not Mono: its code trimming breaks Photon's network calls, and "Start with bots" never appears.
        if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.IL2CPP)
            return "Set Project Settings > Player > Scripting Backend to IL2CPP, then try again.";
        string variations = Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.StandaloneOSX, BuildOptions.None), "Variations");
        if (!Directory.Exists(variations) || !Directory.GetDirectories(variations, "*il2cpp*").Any())
            return "Install \"Mac Build Support (IL2CPP)\" for this Unity version in Unity Hub, then try again.";
        if (Run("/usr/bin/xcode-select", "-p", out _) != 0)
            return "Install Apple's developer tools: run  xcode-select --install  in Terminal, then try again.";
        return null;
    }

    static void BuildApp()
    {
        string oldId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone);
        var excluded = new List<int>();
#if UNITY_STANDALONE_OSX
        var oldArchitecture = UnityEditor.OSXStandalone.UserBuildSettings.architecture;
#endif
        try
        {
#if UNITY_STANDALONE_OSX
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64; // Intel and Apple Silicon
#endif
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, BundleId);

            foreach (int level in QualitySettings.GetActiveQualityLevelsForPlatform("Standalone"))
            {
                if (QualityLevels.Contains(QualitySettings.names[level])) continue;
                if (!QualitySettings.TryExcludePlatformAt("Standalone", level, out Exception error)) throw error;
                excluded.Add(level);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(AppPath));
            BuildSummary summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                locationPathName = AppPath,
            }).summary;

            if (summary.result != BuildResult.Succeeded)
                throw new Exception($"The Mac build ended as {summary.result} with {summary.totalErrors} error(s). See the Console.");
        }
        finally
        {
            foreach (int level in excluded) QualitySettings.TryIncludePlatformAt("Standalone", level, out _);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, oldId);
#if UNITY_STANDALONE_OSX
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = oldArchitecture;
#endif
            AssetDatabase.SaveAssets(); // the build may have written the temporary values to disk
        }
    }

    static void Pack()
    {
        int exitCode = Run("/bin/bash", $"\"{PackScript}\" \"{AppPath}\" \"{InstallerPath}\"", out string output);
        if (exitCode != 0) throw new Exception($"The app was built, but making the installer failed:\n{output}");
        Debug.Log($"[MacInstallerBuild] {output}");
    }

    static int Run(string program, string arguments, out string output)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
        });
        var errors = process.StandardError.ReadToEndAsync(); // read both at once, or a full pipe blocks the script
        output = process.StandardOutput.ReadToEnd() + errors.Result;
        process.WaitForExit();
        return process.ExitCode;
    }
}
