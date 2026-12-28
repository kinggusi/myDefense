using UnityEditor;

public sealed class AuthNativePluginBuild : AssetPostprocessor
{
    private void OnPreprocessAsset()
    {
        var plugin = assetImporter as PluginImporter;
        if (plugin == null) return;
        if (assetPath == "Assets/Plugins/Android/com/mydefense/auth/CredentialVault.java")
        {
            plugin.SetCompatibleWithAnyPlatform(false);
            plugin.SetCompatibleWithEditor(false);
            plugin.SetCompatibleWithPlatform(BuildTarget.Android, true);
        }
        if (assetPath == "Assets/Plugins/iOS/MyDefenseCredentialVault.mm")
        {
            plugin.SetCompatibleWithAnyPlatform(false);
            plugin.SetCompatibleWithEditor(false);
            plugin.SetCompatibleWithPlatform(BuildTarget.iOS, true);
        }
    }

#if UNITY_IOS
    [UnityEditor.Callbacks.PostProcessBuild(100)]
    public static void LinkSecurityFramework(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string projectPath = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(path);
        var project = new UnityEditor.iOS.Xcode.PBXProject();
        project.ReadFromFile(projectPath);
        project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "Security.framework", false);
        project.WriteToFile(projectPath);
    }
#endif
}

#if UNITY_ANDROID
public sealed class AuthAndroidConsumerRules : UnityEditor.Android.IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string rulesPath = System.IO.Path.Combine(path, "proguard-unity.txt");
        const string marker = "# MyDefense credential JNI entry points";
        string existing = System.IO.File.Exists(rulesPath) ? System.IO.File.ReadAllText(rulesPath) : "";
        if (existing.Contains(marker)) return;
        System.IO.File.AppendAllText(rulesPath, "\n" + marker + "\n-keep class com.mydefense.auth.CredentialVault {\n"
            + "    public <init>(...);\n    public byte[] read();\n    public void write(byte[]);\n    public void close();\n}\n");
    }
}
#endif
