using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using MyDefense.Auth;
using NUnit.Framework;
using UnityEditor;

public sealed class MobileCredentialStoreTests
{
    [TestCase("https://192.0.2.1/api/", "https://192.0.2.1/api")]
    [TestCase("https://staging.example.org:8443/api", "https://staging.example.org:8443/api")]
    public void StagingAcceptsOnlyApiRoot(string url, string expected)
        => Assert.AreEqual(expected, RuntimeEnvironmentConfig.RequireStagingApi(url));

    [TestCase(null)]
    [TestCase("http://example.org/api")]
    [TestCase("https://127.0.0.1/api")]
    [TestCase("https://user@example.org/api")]
    [TestCase("https://example.org/api?token=secret")]
    [TestCase("https://example.org/api#fragment")]
    [TestCase("https://example.org/internal/ready")]
    public void StagingRejectsInvalidEndpoints(string url)
        => Assert.Throws<System.ArgumentException>(() => RuntimeEnvironmentConfig.RequireStagingApi(url));

    private const string Endpoint = "https://accounts.example.test/api";
    private static StoredCredential Credential(string refresh = "refresh-one") => new StoredCredential
    { apiBaseUrl = Endpoint, guestSecret = SecureCredentialStore.NewGuestSecret(), refreshToken = refresh, userId = 7 };

    [Test] public void AndroidPluginIsRestrictedToAndroid()
    {
        AssertPlugin("Assets/Plugins/Android/com/mydefense/auth/CredentialVault.java", BuildTarget.Android, BuildTarget.iOS);
    }
    private static void AssertPlugin(string path, BuildTarget included, BuildTarget excluded)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(path);
        Assert.That(importer, Is.InstanceOf<PluginImporter>(), path + " must use Unity PluginImporter for platform restrictions.");
        var plugin = (PluginImporter)importer;
        Assert.That(plugin.GetCompatibleWithAnyPlatform(), Is.False, path);
        Assert.That(plugin.GetCompatibleWithEditor(), Is.False, path);
        Assert.That(plugin.GetCompatibleWithPlatform(included), Is.True, path);
        Assert.That(plugin.GetCompatibleWithPlatform(excluded), Is.False, path);
    }

    [Test] public void WindowsFactoryReopensExistingVersionOneCredentialWithoutMigration()
    {
#if UNITY_EDITOR_WIN
        string directory = Path.Combine(Path.GetTempPath(), "MyDefenseMobileCompatibility-" + Guid.NewGuid().ToString("N"));
        try
        {
            var original = Credential("existing-refresh");
            using (var oldStore = new SecureCredentialStore(directory, Endpoint)) oldStore.Save(original);
            string expectedPath = Path.Combine(directory, SecureCredentialStore.ScopeName(Endpoint) + ".bin");
            Assert.That(File.Exists(expectedPath), Is.True);
            byte[] existingEncryptedFile = File.ReadAllBytes(expectedPath);
            using (var newStore = SecureCredentialStoreFactory.Create(directory, Endpoint, SecureCredentialStoreFactory.LogicalProfile("default", null)))
            {
                var restored = newStore.Load();
                Assert.That(restored.version, Is.EqualTo(1));
                Assert.That(restored.userId, Is.EqualTo(original.userId));
                Assert.That(restored.guestSecret, Is.EqualTo(original.guestSecret));
                Assert.That(restored.refreshToken, Is.EqualTo(original.refreshToken));
                Assert.That(File.ReadAllBytes(expectedPath), Is.EqualTo(existingEncryptedFile));
                Assert.That(Directory.GetFiles(directory, "*.bin").Length, Is.EqualTo(1));
            }
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
#else
        Assert.Ignore("Windows DPAPI compatibility test.");
#endif
    }

    [Test] public void LogicalScopesSeparateGuestDevelopmentAndEndpointsWithoutFilesystemPaths()
    {
        string guest = SecureCredentialStoreFactory.LogicalProfile("default", null);
        string development = SecureCredentialStoreFactory.LogicalProfile("ignored", "jjangash");
        Assert.That(guest, Is.Not.EqualTo(development));
        string scope = SecureCredentialStoreFactory.NativeScope(guest, Endpoint);
        Assert.That(scope.Length, Is.EqualTo(64));
        Assert.That(scope, Is.EqualTo(SecureCredentialStoreFactory.NativeScope(guest, Endpoint)));
        Assert.That(scope, Is.Not.EqualTo(SecureCredentialStoreFactory.NativeScope(development, Endpoint)));
        Assert.That(scope, Is.Not.EqualTo(SecureCredentialStoreFactory.NativeScope(guest, Endpoint + "/other")));
        Assert.That(SecureCredentialStoreFactory.NativeScope("guest:a", "bc"), Is.Not.EqualTo(SecureCredentialStoreFactory.NativeScope("guest:ab", "c")));
        Assert.Throws<InvalidOperationException>(() => SecureCredentialStoreFactory.LogicalProfile("default", "unknown"));
    }
    [Test] public void CodecPreservesExistingVersionOneJsonAndRefreshOnlyAccounts()
    {
        var credential = Credential();
        byte[] bytes = CredentialEnvelopeCodec.Encode(credential, Endpoint);
        var restored = CredentialEnvelopeCodec.Decode(bytes, Endpoint);
        Assert.That(restored.userId, Is.EqualTo(7)); Assert.That(restored.guestSecret, Is.EqualTo(credential.guestSecret));
        restored.guestSecret = null;
        Assert.That(CredentialEnvelopeCodec.Decode(CredentialEnvelopeCodec.Encode(restored, Endpoint), Endpoint).refreshToken, Is.EqualTo("refresh-one"));
    }
    [Test] public void CodecRejectsScopeVersionIdentityAndInvalidSecretBeforeWriting()
    {
        var value = Credential(); value.version = 2;
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Encode(value, Endpoint));
        value.version = 1; value.userId = -1;
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Encode(value, Endpoint));
        value.userId = 7; value.guestSecret = new string('!', 43);
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Encode(value, Endpoint));
        value.guestSecret = new string('A', 42) + "B";
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Encode(value, Endpoint));
        value.guestSecret = null; value.refreshToken = null;
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Encode(value, Endpoint));
        value.refreshToken = "refresh";
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Encode(value, Endpoint + "/wrong"));
    }
    [Test] public void CodecRejectsOversizeMalformedAndInvalidUtf8()
    {
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Decode(new byte[65537], Endpoint));
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Decode(new byte[] { 0xff }, Endpoint));
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Decode(Encoding.UTF8.GetBytes("{broken"), Endpoint));
        var value = Credential(); value.refreshToken = new string('x', 65536);
        Assert.Throws<InvalidDataException>(() => CredentialEnvelopeCodec.Encode(value, Endpoint));
    }
    [Test] public void GuestSecretSurvivesFirstLoginAndRefreshRotationAcrossReopens()
    {
        var vault = new TestVault();
        var initial = new StoredCredential { apiBaseUrl = Endpoint, guestSecret = SecureCredentialStore.NewGuestSecret() };
        using (var store = new NativeSecureCredentialStore(Endpoint, vault))
            store.Save(initial);

        // The guest secret must already be durable if the first HTTP response is lost.
        using (var reopened = new NativeSecureCredentialStore(Endpoint, new TestVault { Stored = vault.Stored }))
        {
            var saved = reopened.Load();
            Assert.That(saved.userId, Is.Zero);
            Assert.That(saved.guestSecret, Is.EqualTo(initial.guestSecret));
            Assert.That(saved.refreshToken, Is.Null.Or.Empty);
        }
        var second = new TestVault { Stored = vault.Stored };
        using (var store = new NativeSecureCredentialStore(Endpoint, second))
        {
            var saved = store.Load();
            saved.userId = 42;
            saved.refreshToken = "first";
            store.Save(saved);
            saved.refreshToken = "rotated";
            store.Save(saved);
        }
        using (var reopened = new NativeSecureCredentialStore(Endpoint, new TestVault { Stored = second.Stored }))
        {
            var saved = reopened.Load();
            Assert.That(saved.userId, Is.EqualTo(42));
            Assert.That(saved.guestSecret, Is.EqualTo(initial.guestSecret));
            Assert.That(saved.refreshToken, Is.EqualTo("rotated"));
        }
    }

    [Test] public void NativeBoundaryClearsBuffersAndPreservesPriorCredentialWhenWriteFails()
    {
        var vault = new TestVault();
        using (var store = new NativeSecureCredentialStore(Endpoint, vault))
        {
            Assert.That(store.Load(), Is.Null);
            store.Save(Credential());
            Assert.That(vault.LastWrite, Is.All.EqualTo(0));
            Assert.That(store.Load().refreshToken, Is.EqualTo("refresh-one"));
            Assert.That(vault.LastRead, Is.All.EqualTo(0));
            vault.FailWrite = true;
            Assert.Throws<IOException>(() => store.Save(Credential("refresh-two")));
            Assert.That(vault.LastWrite, Is.All.EqualTo(0));
            Assert.That(store.Load().refreshToken, Is.EqualTo("refresh-one"));
        }
        Assert.That(vault.Disposed, Is.True);
    }
    [Test] public void NativeReadFailureAndCorruptionNeverBecomeMissingOrOverwrite()
    {
        var vault = new TestVault { ReadFailure = true };
        using (var store = new NativeSecureCredentialStore(Endpoint, vault))
        {
            Assert.Throws<CryptographicException>(() => store.Load());
            Assert.Throws<CryptographicException>(() => store.Save(Credential()));
            Assert.That(vault.Writes, Is.Zero);
            vault.ReadFailure = false; vault.Stored = Encoding.UTF8.GetBytes("{}");
            Assert.Throws<InvalidDataException>(() => store.Save(Credential()));
            Assert.That(vault.Writes, Is.Zero);
            Assert.That(Encoding.UTF8.GetString(vault.Stored), Is.EqualTo("{}"));
        }
    }
    [Test] public void DisposedNativeStoreRejectsUse()
    {
        var store = new NativeSecureCredentialStore(Endpoint, new TestVault()); store.Dispose(); store.Dispose();
        Assert.Throws<ObjectDisposedException>(() => store.Load());
        Assert.Throws<ObjectDisposedException>(() => store.Save(Credential()));
    }
    internal sealed class TestVault : ICredentialVault
    {
        public byte[] Stored, LastWrite, LastRead;
        public bool FailWrite, ReadFailure, Disposed;
        public int Writes;
        public byte[] Read()
        {
            if (ReadFailure) throw new CryptographicException("Simulated device key unavailable.");
            LastRead = Stored == null ? null : (byte[])Stored.Clone(); return LastRead;
        }
        public void Write(byte[] value)
        {
            LastWrite = value; if (FailWrite) throw new IOException("Simulated durable write failure.");
            Stored = (byte[])value.Clone(); Writes++;
        }
        public void Dispose() { Disposed = true; }
    }
}
