using System;

/// <summary>
/// Resolves non-secret runtime endpoints without storing environment-specific
/// values in scenes, prefabs, or tracked source files.
///
/// Development defaults remain local. CI, a standalone build, or the Unity
/// Editor can override them with environment variables or command-line args.
/// </summary>
public static class RuntimeEnvironmentConfig
{
    public const string DefaultApiBaseUrl = "http://localhost:8080/api";

#if UNITY_EDITOR
    // The menu pins both values for this Editor session, including Play domain reloads.
    public const string EditorApiKey = "MyDefense.Server.StagingApi";
    public const string EditorPhotonKey = "MyDefense.Server.StagingPhoton";
    private static string EditorApi => UnityEditor.SessionState.GetString(EditorApiKey, "");
    public static bool IsEditorStaging => EditorApi.Length != 0;
#endif

#if UNITY_ANDROID && MYDEFENSE_ANDROID_STAGING && !UNITY_EDITOR
    // The staging builder sets the endpoint on the in-memory build copy only.
    // Android intent arguments must never redirect credentials to another host.
    public static string EnvironmentName => "staging";
    private static string stagingUrl;
    public static string ApiBaseUrl => stagingUrl ?? throw new InvalidOperationException("Staging endpoint not initialized.");
    public static bool HasApiBaseUrlOverride => true;
    public static string ResolveNetworkUrl(string serializedUrl)
    {
        var url = RequireStagingApi(serializedUrl);
        if (stagingUrl != null && stagingUrl != url)
            throw new InvalidOperationException("Staging endpoint changed.");
        return stagingUrl = url;
    }
#else
    public static string EnvironmentName =>
#if UNITY_EDITOR
        IsEditorStaging ? "staging" :
#endif
        ReadOverride("MYDEFENSE_ENV", "env") ?? "local";

    public static string ApiBaseUrl =>
#if UNITY_EDITOR
        IsEditorStaging ? RequireStagingApi(EditorApi) :
#endif
        NormalizeBaseUrl(ReadOverride("MYDEFENSE_API_BASE_URL", "apiBaseUrl") ?? DefaultApiBaseUrl);

    public static bool HasApiBaseUrlOverride =>
#if UNITY_EDITOR
        IsEditorStaging ||
#endif
        !string.IsNullOrWhiteSpace(ReadOverride("MYDEFENSE_API_BASE_URL", "apiBaseUrl"));
    public static string ResolveNetworkUrl(string serializedUrl) => HasApiBaseUrlOverride
        ? ApiBaseUrl : string.IsNullOrWhiteSpace(serializedUrl) ? DefaultApiBaseUrl : serializedUrl;
#endif

    public static string RequireStagingApi(string endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint) ||
            !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.AbsolutePath != "/api" && uri.AbsolutePath != "/api/"))
            throw new ArgumentException("Set MYDEFENSE_API_BASE_URL to https://<staging-host>/api.");
        return uri.GetLeftPart(UriPartial.Authority) + "/api";
    }

    public static string PhotonFusionAppId =>
#if UNITY_EDITOR
        IsEditorStaging ? UnityEditor.SessionState.GetString(EditorPhotonKey, "") :
#endif
        ReadOverride("MYDEFENSE_PHOTON_APP_ID", "photonAppId");

    public static string FusionSessionName =>
        ReadOverride("MYDEFENSE_FUSION_SESSION", "fusionSession") ?? "MyDefense-Dev";

    public static string FusionUserId =>
        ReadOverride("MYDEFENSE_FUSION_USER_ID", "fusionUserId");

    public static string FusionRole =>
        (ReadOverride("MYDEFENSE_FUSION_ROLE", "fusionRole") ?? "auto").ToLowerInvariant();

    private static string ReadOverride(string environmentVariable, string commandLineName)
    {
        string commandLineValue = ReadCommandLine(commandLineName);
        if (!string.IsNullOrWhiteSpace(commandLineValue))
            return commandLineValue.Trim();

        string environmentValue = Environment.GetEnvironmentVariable(environmentVariable);
        return string.IsNullOrWhiteSpace(environmentValue)
            ? null
            : environmentValue.Trim();
    }

    private static string ReadCommandLine(string name)
    {
        string prefix = "-" + name + "=";
        foreach (string argument in Environment.GetCommandLineArgs())
        {
            if (argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return argument.Substring(prefix.Length);
        }

        return null;
    }

    private static string NormalizeBaseUrl(string value)
    {
        string normalized = value.Trim();
        while (normalized.EndsWith("/", StringComparison.Ordinal))
            normalized = normalized.Substring(0, normalized.Length - 1);
        return normalized;
    }
}
