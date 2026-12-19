#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;

// Optional QA-only overlay for the new isolated player. Copy into that clone only.
internal static class QaStartupMute
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    private static void MuteBeforeSplash()
    {
        if (Environment.GetEnvironmentVariable("MYDEFENSE_QA_MUTE") == "1")
        {
            AudioListener.volume = 0f;
            Debug.Log("[QA] Battle audio output gain=0; SFX and music sources remain active.");
        }
    }
}
#endif
