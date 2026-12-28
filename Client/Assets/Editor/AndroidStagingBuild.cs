using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

public sealed class AndroidStagingBuild : IProcessSceneWithReport
{
    private const string Package = "com.mydefensegame.staging";
    private static string endpoint;
    public int callbackOrder => 100;

    [MenuItem("MyDefense/Build/Android Staging APK")]
    public static void Build()
    {
        string url = RuntimeEnvironmentConfig.RequireStagingApi(Environment.GetEnvironmentVariable("MYDEFENSE_API_BASE_URL"));
        BuildApk(url, null);
    }

    // GameCI -executeMethod: never substitute a local environment URL or signing key.
    public static void BuildCI()
    {
        var options = ParseCiArguments(Environment.GetCommandLineArgs());
        BuildApk(options.url, options.versionCode, options.fastBuild);
    }

    internal static (string url, int versionCode, bool fastBuild) ParseCiArguments(string[] args)
    {
        string Required(string name)
        {
            int index = Array.IndexOf(args, name);
            if (index < 0 || index != Array.LastIndexOf(args, name) || index + 1 >= args.Length
                || string.IsNullOrWhiteSpace(args[index + 1]) || args[index + 1].StartsWith("-", StringComparison.Ordinal))
                throw new BuildFailedException($"Specify {name} and its value exactly once.");
            return args[index + 1];
        }

        string url = Required("-myDefenseApiBaseUrl");
        string version = Required("-myDefenseVersionCode");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || !IPAddress.TryParse(uri.Host, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork
            || url != $"https://{ip}/api" || !IsPublicIp(ip.GetAddressBytes()))
            throw new BuildFailedException("Expected -myDefenseApiBaseUrl https://<public IPv4>/api.");
        if (!int.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out int code)
            || code < 1 || code > 2100000000 || version != code.ToString(CultureInfo.InvariantCulture))
            throw new BuildFailedException("Expected -myDefenseVersionCode between 1 and 2100000000.");
        const string fastFlag = "-myDefenseFastBuild";
        int index = Array.IndexOf(args, fastFlag);
        if (index != Array.LastIndexOf(args, fastFlag))
            throw new BuildFailedException($"Specify {fastFlag} at most once.");
        return (RuntimeEnvironmentConfig.RequireStagingApi(url), code, index >= 0);
    }

    private static bool IsPublicIp(byte[] ip)
    {
        // Exclude private, loopback, link-local, CGNAT, test and reserved ranges.
        int a = ip[0], b = ip[1], c = ip[2];
        return !(a == 0 || a == 10 || a == 127 || a >= 224
            || (a == 100 && b >= 64 && b <= 127)
            || (a == 169 && b == 254) || (a == 172 && b >= 16 && b <= 31)
            || (a == 192 && (b == 168 || (b == 0 && (c == 0 || c == 2)) || (b == 88 && c == 99)))
            || (a == 198 && (b == 18 || b == 19 || (b == 51 && c == 100)))
            || (a == 203 && b == 0 && c == 113));
    }

    private static void BuildApk(string url, int? ciVersion, bool fastBuild = false)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new BuildFailedException("Switch the active build target to Android first.");

        string output = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "Builds", "MyDefense-Staging.apk"));
        var target = NamedBuildTarget.Android;
        var originalId = PlayerSettings.GetApplicationIdentifier(target);
        var originalBundle = EditorUserBuildSettings.buildAppBundle;
        var originalExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        var originalVersion = PlayerSettings.Android.bundleVersionCode;
        var originalSigning = PlayerSettings.Android.useCustomKeystore;
        var originalGeneration = PlayerSettings.GetIl2CppCodeGeneration(target);
        try
        {
            if (ciVersion.HasValue)
            {
                PlayerSettings.Android.bundleVersionCode = ciVersion.Value;
                PlayerSettings.Android.useCustomKeystore = false;
                if (fastBuild)
                    PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSize);
            }
            PlayerSettings.SetApplicationIdentifier(target, Package);
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            endpoint = url;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                target = BuildTarget.Android,
                scenes = new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/Battle.unity" },
                locationPathName = output,
                // Reprocess the scene copies even when rebuilding for a different host.
                options = BuildOptions.CleanBuildCache,
                extraScriptingDefines = new[] { "MYDEFENSE_ANDROID_STAGING" }
            });
            if (report == null || report.summary.result != BuildResult.Succeeded || !File.Exists(output))
                throw new BuildFailedException("Android staging APK build failed.");
        }
        finally
        {
            endpoint = null;
            if (ciVersion.HasValue)
            {
                PlayerSettings.Android.useCustomKeystore = originalSigning;
                PlayerSettings.Android.bundleVersionCode = originalVersion;
                if (fastBuild)
                    PlayerSettings.SetIl2CppCodeGeneration(target, originalGeneration);
            }
            EditorUserBuildSettings.exportAsGoogleAndroidProject = originalExport;
            EditorUserBuildSettings.buildAppBundle = originalBundle;
            PlayerSettings.SetApplicationIdentifier(target, originalId);
        }
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (endpoint == null || report == null || report.summary.platform != BuildTarget.Android) return;
        var managers = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<NetworkManager>(true)).ToArray();
        if (managers.Length != 1)
            throw new BuildFailedException("Expected exactly one NetworkManager in " + scene.path);
        managers[0].BaseUrl = endpoint;
    }
}
