#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;

namespace MyDefense.Auth
{
    public sealed class AndroidCredentialVault : ICredentialVault
    {
        private AndroidJavaObject vault;
        public AndroidCredentialVault(string scope)
        {
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                vault = new AndroidJavaObject("com.mydefense.auth.CredentialVault", activity, scope);
        }
        // JNI's byte[] is signed. Copy the bit pattern unchanged, even for non-ASCII JSON.
        public byte[] Read()
        {
            var result = vault.Call<sbyte[]>("read");
            if (result == null) return null;
            try
            {
                byte[] bytes = new byte[result.Length];
                Buffer.BlockCopy(result, 0, bytes, 0, result.Length);
                return bytes;
            }
            finally { Array.Clear(result, 0, result.Length); }
        }
        public void Write(byte[] value)
        {
            var input = new sbyte[value.Length];
            try
            {
                Buffer.BlockCopy(value, 0, input, 0, value.Length);
                vault.Call("write", (object)input);
            }
            finally { Array.Clear(input, 0, input.Length); }
        }
        public void Dispose()
        {
            if (vault == null) return;
            try { vault.Call("close"); }
            finally { vault.Dispose(); vault = null; }
        }
    }
}
#endif
