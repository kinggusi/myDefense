using System;
using System.IO;
using System.Linq;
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
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new BuildFailedException("Switch the active build target to Android first.");

        string url = RuntimeEnvironmentConfig.RequireStagingApi(Environment.GetEnvironmentVariable("MYDEFENSE_API_BASE_URL"));
        var target = NamedBuildTarget.Android;
        var originalId = PlayerSettings.GetApplicationIdentifier(target);
        var originalBundle = EditorUserBuildSettings.buildAppBundle;
        var originalExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        try
        {
            PlayerSettings.SetApplicationIdentifier(target, Package);
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            Directory.CreateDirectory("Builds");
            endpoint = url;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                target = BuildTarget.Android,
                scenes = new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/Battle.unity" },
                locationPathName = "Builds/MyDefense-Staging.apk",
                // Reprocess the scene copies even when rebuilding for a different host.
                options = BuildOptions.CleanBuildCache,
                extraScriptingDefines = new[] { "MYDEFENSE_ANDROID_STAGING" }
            });
            if (report == null || report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Android staging APK build failed.");
        }
        finally
        {
            endpoint = null;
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
