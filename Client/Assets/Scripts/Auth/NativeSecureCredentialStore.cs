using System;

namespace MyDefense.Auth
{
    // Native implementations return null only for an absent item, and throw for every protection failure.
    public interface ICredentialVault : IDisposable
    {
        byte[] Read();
        void Write(byte[] value);
    }
    public sealed class NativeSecureCredentialStore : ISecureCredentialStore
    {
        private readonly string endpoint;
        private ICredentialVault vault;
        public NativeSecureCredentialStore(string endpoint, ICredentialVault vault)
        { this.endpoint = endpoint; this.vault = vault ?? throw new ArgumentNullException(nameof(vault)); }
        public StoredCredential Load()
        {
            if (vault == null) throw new ObjectDisposedException(nameof(NativeSecureCredentialStore));
            byte[] bytes = vault.Read();
            if (bytes == null) return null;
            try { return CredentialEnvelopeCodec.Decode(bytes, endpoint); }
            finally { Array.Clear(bytes, 0, bytes.Length); }
        }
        public void Save(StoredCredential credential)
        {
            if (vault == null) throw new ObjectDisposedException(nameof(NativeSecureCredentialStore));
            byte[] bytes = CredentialEnvelopeCodec.Encode(credential, endpoint);
            try { Load(); vault.Write(bytes); }
            finally { Array.Clear(bytes, 0, bytes.Length); }
        }
        public void Dispose() { var previous = vault; vault = null; previous?.Dispose(); }
    }
}
