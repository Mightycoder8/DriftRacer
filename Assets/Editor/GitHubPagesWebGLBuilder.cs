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
    private const string PortalScenePath = "Assets/Scenes/DriftRacerPortal.unity";
    private const string CrazyGamesBasicScenePath = "Assets/Scenes/DriftRacerCrazyGamesBasic.unity";
    private const string IconAssetPath = "Assets/Sprites/DriftRacerIcon.png";
    private const string OutputFolder = "docs";
    private const string PortalOutputFolder = "PortalWebGLBuild";
    private const string CrazyGamesBasicOutputFolder = "CrazyGamesBasicBuild";

    [MenuItem("DriftRacer/Apply GitHub Pages WebGL Settings")]
    public static void ApplyGitHubPagesSettings()
    {
        PlayerSettings.companyName = "KXR STUDIO";
        PlayerSettings.productName = "DriftRacer";
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.backgroundColor = Color.black;

        // Assign Default + All Platform Icon Sizes
        ApplyAllUnityIconSizesInternal(saveAssets: false);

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

    [MenuItem("DriftRacer/Build Portal Edition (PortalWebGLBuild/)")]
    public static void BuildPortalEdition()
    {
        BuildSingleSceneWebGL(PortalScenePath, PortalOutputFolder);
    }

    [MenuItem("DriftRacer/Build Portal Edition to GitHub Pages (docs/)")]
    public static void BuildPortalToDocs()
    {
        BuildSingleSceneWebGL(PortalScenePath, OutputFolder);
    }

    [MenuItem("DriftRacer/Build CrazyGames Basic Launch (CrazyGamesBasicBuild/)")]
    public static void BuildCrazyGamesBasicLaunch()
    {
        BuildSingleSceneWebGL(CrazyGamesBasicScenePath, CrazyGamesBasicOutputFolder);
    }

    [MenuItem("DriftRacer/Apply All Unity Icon Sizes")]
    public static void ApplyAllUnityIconSizes()
    {
        ApplyAllUnityIconSizesInternal(saveAssets: true);
    }

    static void ApplyAllUnityIconSizesInternal(bool saveAssets)
    {
        Texture2D master = AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath);
        if (master != null)
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { master }, IconKind.Any);

        int[] standaloneSizes = PlayerSettings.GetIconSizes(UnityEditor.Build.NamedBuildTarget.Standalone, IconKind.Any);
        if (standaloneSizes != null && standaloneSizes.Length > 0)
        {
            Texture2D[] icons = new Texture2D[standaloneSizes.Length];
            for (int i = 0; i < standaloneSizes.Length; i++)
                icons[i] = LoadIconForSize(standaloneSizes[i], master);
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Standalone, icons, IconKind.Any);
        }

        if (saveAssets)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("[DriftRacer] Attached all DriftRacer icon sizes to Unity Project Settings.");
        }
    }

    static Texture2D LoadIconForSize(int size, Texture2D fallback)
    {
        string path = $"Assets/Sprites/Icons/DriftRacerIcon_{size}.png";
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        return tex != null ? tex : fallback;
    }

    [MenuItem("DriftRacer/Reset Local Save Data")]
    public static void ResetLocalSaveData()
    {
        if (EditorUtility.DisplayDialog(
            "Reset DriftRacer Save Data",
            "Clear all saved levels, PB times, ghosts, coins, unlocked cars/themes, and tutorial progress?",
            "Reset Save",
            "Cancel"))
        {
            GameSaveManager.ResetAllProgress();
            Debug.Log("[DriftRacer] All local save data cleared.");
        }
    }

    static void BuildSingleSceneWebGL(string scenePath, string outFolder)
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
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };

        if (!Directory.Exists(outFolder))
            Directory.CreateDirectory(outFolder);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = outFolder,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            EnsureNoJekyll(outFolder);
            Debug.Log($"[DriftRacer] Portal WebGL build succeeded! Exported '{scenePath}' to '{outFolder}/' ({report.summary.totalSize / (1024f * 1024f):0.2} MB).");
        }
        else
        {
            Debug.LogError($"[DriftRacer] Portal WebGL build failed: {report.summary.result}");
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
