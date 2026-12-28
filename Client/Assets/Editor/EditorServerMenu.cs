using System;
using System.IO;
using UnityEditor;
using UnityEngine;

internal static class EditorServerMenu
{
    private const string Local = "Tools/MyDefense/Server/Local";
    private const string Staging = "Tools/MyDefense/Server/Staging";
    private const string SettingsFile = "UserSettings/MyDefenseStaging.local.json";

    [Serializable]
    private sealed class Settings
    {
        public string apiBaseUrl = "";
        public string photonAppId = "";
    }

    [MenuItem(Local, true)]
    private static bool ValidateLocal() => Validate(Local, false);

    [MenuItem(Staging, true)]
    private static bool ValidateStaging() => Validate(Staging, true);

    private static bool Validate(string item, bool staging)
    {
        Menu.SetChecked(item, RuntimeEnvironmentConfig.IsEditorStaging == staging);
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [MenuItem(Local)]
    internal static void SelectLocal()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.EraseString(RuntimeEnvironmentConfig.EditorApiKey);
        SessionState.EraseString(RuntimeEnvironmentConfig.EditorPhotonKey);
    }

    [MenuItem(Staging)]
    private static void SelectStaging()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        try
        {
            ApplyStaging(File.ReadAllText(Path.Combine(Application.dataPath, "..", SettingsFile)));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            EditorUtility.DisplayDialog("Staging 설정 확인",
                $"{SettingsFile}의 apiBaseUrl(HTTPS /api)과 photonAppId를 확인하세요. 기존 선택은 유지됩니다.", "확인");
        }
    }

    internal static void ApplyStaging(string json)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var settings = JsonUtility.FromJson<Settings>(json);
        string api = RuntimeEnvironmentConfig.RequireStagingApi(settings?.apiBaseUrl);
        if (!Guid.TryParseExact(settings.photonAppId, "D", out var id) || id == Guid.Empty)
            throw new ArgumentException("Invalid staging Photon application ID.");
        SessionState.SetString(RuntimeEnvironmentConfig.EditorPhotonKey, id.ToString("D"));
        SessionState.SetString(RuntimeEnvironmentConfig.EditorApiKey, api);
    }
}
