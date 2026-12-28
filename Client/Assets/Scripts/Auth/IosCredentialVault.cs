#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace MyDefense.Auth
{
    public sealed class IosCredentialVault : ICredentialVault
    {
        private static readonly HashSet<string> Leases = new HashSet<string>();
        private readonly string scope;
        private bool disposed;
        public IosCredentialVault(string scope)
        {
            lock (Leases) { if (!Leases.Add(scope)) throw new IOException("Credential scope is already open."); }
            this.scope = scope;
        }
        public byte[] Read()
        {
            if (disposed) throw new ObjectDisposedException(nameof(IosCredentialVault));
            IntPtr data; int length;
            int status = MDAccountRead(scope, out data, out length);
            try
            {
                if (status == 0) return null;
                if (status != 1 || data == IntPtr.Zero || length <= 0 || length > CredentialEnvelopeCodec.MaximumBytes)
                    throw new CryptographicException("Keychain credential unavailable.");
                var bytes = new byte[length]; Marshal.Copy(data, bytes, 0, length); return bytes;
            }
            finally { if (data != IntPtr.Zero) MDAccountFree(data, length); }
        }
        public void Write(byte[] value)
        {
            if (disposed) throw new ObjectDisposedException(nameof(IosCredentialVault));
            if (MDAccountWrite(scope, value, value.Length) != 1) throw new CryptographicException("Keychain credential write failed.");
        }
        public void Dispose() { if (disposed) return; disposed = true; lock (Leases) Leases.Remove(scope); }
        [DllImport("__Internal")] private static extern int MDAccountRead(string scope, out IntPtr data, out int length);
        [DllImport("__Internal")] private static extern int MDAccountWrite(string scope, byte[] data, int length);
        [DllImport("__Internal")] private static extern void MDAccountFree(IntPtr data, int length);
    }
}
#endif
