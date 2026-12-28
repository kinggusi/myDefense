using System;

namespace MyDefense.Auth
{
    public static class SecureCredentialStoreFactory
    {
        public static string LogicalProfile(string profile, string developmentAccount)
        {
            if (!string.IsNullOrEmpty(developmentAccount))
            {
                if (!DevelopmentLoginPolicy.IsKnownAccount(developmentAccount)) throw new InvalidOperationException("Unknown development account.");
                return "development:" + developmentAccount;
            }
            return "guest:" + (profile ?? "default");
        }
        public static string NativeScope(string logicalProfile, string endpoint)
        {
            if (string.IsNullOrEmpty(logicalProfile) || string.IsNullOrEmpty(endpoint)) throw new ArgumentException("Credential scope required.");
            // Length prefix avoids ambiguous concatenation; never include sandbox/container paths.
            return SecureCredentialStore.ScopeName("v1:" + logicalProfile.Length + ":" + logicalProfile + endpoint);
        }
        public static ISecureCredentialStore Create(string directory, string endpoint, string logicalProfile)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            return new SecureCredentialStore(directory, endpoint);
#elif UNITY_ANDROID && !UNITY_EDITOR
            return new NativeSecureCredentialStore(endpoint, new AndroidCredentialVault(NativeScope(logicalProfile, endpoint)));
#elif UNITY_IOS && !UNITY_EDITOR
            return new NativeSecureCredentialStore(endpoint, new IosCredentialVault(NativeScope(logicalProfile, endpoint)));
#else
            throw new PlatformNotSupportedException("Secure account storage is unavailable on this platform.");
#endif
        }
    }
}
