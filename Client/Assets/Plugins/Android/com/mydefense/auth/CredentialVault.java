package com.mydefense.auth;

import android.content.Context;
import android.os.Build;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.AtomicFile;
import java.io.*;
import java.nio.channels.FileChannel;
import java.nio.channels.FileLock;
import java.nio.charset.StandardCharsets;
import java.security.KeyStore;
import java.util.Arrays;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

/** Device-only credentials. Never regenerate a key while an existing encrypted item remains. */
public final class CredentialVault implements AutoCloseable {
    private static final int MAX_PLAIN = 65536, MAX_FILE = MAX_PLAIN + 64;
    private final String alias;
    private final byte[] aad;
    private final AtomicFile file;
    private final File base;
    private RandomAccessFile leaseFile;
    private FileChannel channel;
    private FileLock lease;
    private boolean closed;
    public CredentialVault(Context context, String scope) throws Exception {
        if (Build.VERSION.SDK_INT < 23 || scope == null || !scope.matches("[0-9a-f]{64}"))
            throw new IOException("Secure account storage is unavailable.");
        alias = "mydefense.account.v1." + scope;
        aad = alias.getBytes(StandardCharsets.UTF_8);
        File directory = new File(context.getApplicationContext().getNoBackupFilesDir(), "mydefense-auth");
        if (!directory.isDirectory() && !directory.mkdirs()) throw new IOException("Credential directory unavailable.");
        base = new File(directory, scope + ".bin");
        file = new AtomicFile(base);
        try {
            leaseFile = new RandomAccessFile(new File(directory, scope + ".lock"), "rw");
            channel = leaseFile.getChannel();
            lease = channel.tryLock();
            if (lease == null) throw new IOException("Credential scope is already open.");
        } catch (Exception error) { close(); throw new IOException("Credential scope unavailable."); }
    }
    private void requireOpen() throws IOException { if (closed) throw new IOException("Credential store closed."); }
    private KeyStore keyStore() throws Exception { KeyStore store = KeyStore.getInstance("AndroidKeyStore"); store.load(null); return store; }
    private boolean exists() { return base.exists() || new File(base.getPath() + ".bak").exists(); }
    private SecretKey key(boolean create) throws Exception {
        KeyStore store = keyStore();
        if (store.containsAlias(alias)) {
            java.security.Key existing = store.getKey(alias, null);
            if (!(existing instanceof SecretKey)) throw new IOException("Credential protection unavailable.");
            return (SecretKey) existing;
        }
        if (!create || exists()) throw new IOException("Credential protection unavailable.");
        KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore");
        generator.init(new KeyGenParameterSpec.Builder(alias, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
            .setKeySize(256).setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).setRandomizedEncryptionRequired(true).build());
        return generator.generateKey();
    }
    public synchronized byte[] read() throws Exception {
        requireOpen();
        if (!exists()) {
            // A partial first write is not evidence of an empty credential store.
            if (new File(base.getPath() + ".new").exists())
                throw new IOException("Protected credential write was interrupted.");
            return null;
        }
        byte[] encrypted = null;
        try (FileInputStream input = file.openRead(); ByteArrayOutputStream output = new ByteArrayOutputStream()) {
            byte[] buffer = new byte[4096]; int count;
            while ((count = input.read(buffer)) != -1) {
                if (output.size() + count > MAX_FILE) throw new IOException("Credential envelope too large.");
                output.write(buffer, 0, count);
            }
            encrypted = output.toByteArray();
            if (encrypted.length < 30 || encrypted[0] != 1 || encrypted[1] != 12) throw new IOException("Credential envelope invalid.");
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.DECRYPT_MODE, key(false), new GCMParameterSpec(128, encrypted, 2, 12));
            cipher.updateAAD(aad);
            byte[] plain = cipher.doFinal(encrypted, 14, encrypted.length - 14);
            if (plain.length == 0 || plain.length > MAX_PLAIN) { Arrays.fill(plain, (byte)0); throw new IOException("Credential envelope invalid."); }
            return plain;
        } catch (Exception error) { throw new IOException("Protected credential cannot be read."); }
        finally { if (encrypted != null) Arrays.fill(encrypted, (byte)0); }
    }
    public synchronized void write(byte[] value) throws Exception {
        requireOpen();
        if (value == null || value.length == 0 || value.length > MAX_PLAIN) throw new IOException("Credential envelope invalid.");
        // Authenticate the old item before replacing it. Corruption/key loss must not silently reset identity.
        if (exists()) { byte[] previous = read(); Arrays.fill(previous, (byte)0); }
        byte[] encrypted = null;
        FileOutputStream output = null;
        try {
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.ENCRYPT_MODE, key(true));
            byte[] iv = cipher.getIV();
            if (iv.length != 12) throw new IOException("Credential protection unavailable.");
            cipher.updateAAD(aad);
            encrypted = cipher.doFinal(value);
            output = file.startWrite();
            output.write(1); output.write(12); output.write(iv); output.write(encrypted);
            output.flush(); output.getFD().sync();
            file.finishWrite(output); output = null;
            // AtomicFile can log a rename failure without throwing. Do not acknowledge an uncommitted credential.
            byte[] committed = read();
            try {
                if (committed == null || !java.security.MessageDigest.isEqual(committed, value))
                    throw new IOException("Credential durable verification failed.");
            } finally { if (committed != null) Arrays.fill(committed, (byte)0); }
        } catch (Exception error) {
            if (output != null) file.failWrite(output);
            throw new IOException("Protected credential cannot be saved.");
        } finally {
            Arrays.fill(value, (byte)0);
            if (encrypted != null) Arrays.fill(encrypted, (byte)0);
        }
    }
    public synchronized void close() {
        if (closed) return; closed = true;
        try { if (lease != null) lease.release(); } catch (IOException ignored) { }
        try { if (channel != null) channel.close(); } catch (IOException ignored) { }
        try { if (leaseFile != null) leaseFile.close(); } catch (IOException ignored) { }
    }
}
