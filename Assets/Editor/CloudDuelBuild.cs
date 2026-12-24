using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CloudDuelBuild
{
    public const string ScenePath = "Assets/Duel/CloudDuel.unity";

    [MenuItem("Cloud Duel/Build Windows x64 ZIP")]
    public static void Windows() => Build(false, true);

    [MenuItem("Cloud Duel/Build Windows x64 EXE")]
    public static void Player() => Build(false, false);

    public static void Validation() => Build(true, false);

    private static void Build(bool validation, bool zip)
    {
        string directory = Path.GetFullPath(validation ? "test/Verification" : "Release/CloudDuel-Win64");
        Directory.CreateDirectory(directory);
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(directory, "CloudDuel.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
            extraScriptingDefines = validation ? new[] { "CLOUD_DUEL_REPLAY" } : Array.Empty<string>()
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Windows build failed: " + report.summary.result);
        Debug.Log("Cloud Duel Windows x64 built at " + directory);
        if (validation) return;
        InstallRuntime(directory);
        if (zip) Package(directory);
    }

    private static string FindRuntime()
    {
        string configured = Environment.GetEnvironmentVariable("CLOUD_DUEL_CRT");
        if (!string.IsNullOrEmpty(configured)) return configured;
        string vs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Microsoft Visual Studio", "2022");
        if (Directory.Exists(vs))
        {
            foreach (string edition in Directory.GetDirectories(vs))
            {
                string root = Path.Combine(edition, "VC", "Redist", "MSVC");
                if (!Directory.Exists(root)) continue;
                foreach (string version in Directory.GetDirectories(root).OrderByDescending(v => v))
                {
                    string folder = Path.Combine(version, "x64", "Microsoft.VC143.CRT");
                    if (Directory.Exists(folder)) return folder;
                }
            }
        }
        throw new DirectoryNotFoundException("Set CLOUD_DUEL_CRT to the Visual C++ x64 redistributable folder.");
    }

    private static void InstallRuntime(string directory)
    {
        string runtime = FindRuntime();
        foreach (string file in new[] { "concrt140.dll", "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll" })
            File.Copy(Path.Combine(runtime, file), Path.Combine(directory, file), true);

        string licenses = Directory.CreateDirectory(Path.Combine(directory, "Licenses")).FullName;
        var plugin = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.github.homuler.mediapipe/package.json");
        File.Copy(Path.Combine(plugin.resolvedPath, "LICENSE.md"), Path.Combine(licenses, "MediaPipeUnityPlugin-LICENSE.md"), true);
        File.Copy(Path.Combine(plugin.resolvedPath, "Third Party Notices.md"), Path.Combine(licenses, "MediaPipeUnityPlugin-Third-Party-Notices.md"), true);
        File.Copy("Assets/Mistbound/Resources/Mistbound/Fonts/OFL.txt", Path.Combine(licenses, "SourceHanSans-OFL.txt"), true);
        File.Copy("Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt", Path.Combine(licenses, "LiberationSans-OFL.txt"), true);
        File.WriteAllText(Path.Combine(directory, "怎么玩.txt"), File.ReadAllText("怎么玩.txt"), new UTF8Encoding(true));

    }

    private static void Package(string directory)
    {
        string release = Directory.CreateDirectory("Release").FullName;
        string zip = Path.Combine(release, "CloudDuel-Win64.zip");
        using (var stream = new FileStream(zip + ".partial", FileMode.Create))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, false, Encoding.UTF8))
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                string name = file.Substring(directory.Length + 1).Replace('\\', '/');
                if (name.Contains("BackUpThisFolder_ButDontShipItWithYourGame") || name.EndsWith(".pdb")) continue;
                archive.CreateEntryFromFile(file, "CloudDuel-Win64/" + name, System.IO.Compression.CompressionLevel.Optimal);
            }
        }
        if (File.Exists(zip)) File.Replace(zip + ".partial", zip, null);
        else File.Move(zip + ".partial", zip);
        Debug.Log("Cloud Duel ZIP saved at " + zip);
    }
}
