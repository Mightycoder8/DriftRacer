using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;

/// <summary>
/// Prepares and exports DriftRacer WebGL builds directly for GitHub Pages (docs/),
/// automatically adding .nojekyll and enforcing Gzip + Decompression Fallback.
/// </summary>
public static class GitHubPagesWebGLBuilder
{
    private const string MainScenePath = "Assets/Scenes/DriftRacer.unity";
    private const string IconAssetPath = "Assets/Sprites/DriftRacerIcon.png";
    private const string OutputFolder = "docs";

    [MenuItem("DriftRacer/Apply GitHub Pages WebGL Settings")]
    public static void ApplyGitHubPagesSettings()
    {
        PlayerSettings.companyName = "KXR STUDIO";
        PlayerSettings.productName = "DriftRacer";
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.backgroundColor = Color.black;

        // Assign Default Game Icon
        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath);
        if (icon != null)
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

        // GitHub Pages-compatible WebGL settings (Gzip + Decompression Fallback)
        PlayerSettings.WebGL.template = "PROJECT:DriftRacerWeb";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.showDiagnostics = false;
        PlayerSettings.WebGL.nameFilesAsHashes = false;

        // Ensure DriftRacer.unity is Scene 0
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MainScenePath, true)
        };

        AssetDatabase.SaveAssets();
        Debug.Log("[DriftRacer] Applied GitHub Pages WebGL settings, Default Icon, and Build Scene 0.");
    }

    [MenuItem("DriftRacer/Build for GitHub Pages (docs/)")]
    public static void BuildToDocsFolder()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            EditorUtility.DisplayDialog(
                "WebGL Module Missing",
                "Please install WebGL Build Support for Unity 6000.0.59f2 in Unity Hub first.",
                "OK"
            );
            return;
        }

        ApplyGitHubPagesSettings();

        if (!Directory.Exists(OutputFolder))
            Directory.CreateDirectory(OutputFolder);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { MainScenePath },
            locationPathName = OutputFolder,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            EnsureNoJekyll(OutputFolder);
            Debug.Log($"[DriftRacer] WebGL build succeeded! Exported to '{OutputFolder}/' ({report.summary.totalSize / (1024f * 1024f):0.2} MB). Commit & push to go live on GitHub Pages.");
        }
        else
        {
            Debug.LogError($"[DriftRacer] WebGL build failed: {report.summary.result}");
        }
    }

    [PostProcessBuild(100)]
    public static void OnPostProcessBuild(BuildTarget target, string pathToBuiltProject)
    {
        if (target == BuildTarget.WebGL)
            EnsureNoJekyll(pathToBuiltProject);
    }

    static void EnsureNoJekyll(string buildDir)
    {
        if (string.IsNullOrEmpty(buildDir) || !Directory.Exists(buildDir)) return;
        string noJekyll = Path.Combine(buildDir, ".nojekyll");
        if (!File.Exists(noJekyll))
            File.WriteAllText(noJekyll, string.Empty);
    }
}
