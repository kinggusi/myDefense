using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace MyDefense.Auth
{
    public static class CredentialEnvelopeCodec
    {
        public const int MaximumBytes = 65536;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        public static void Validate(StoredCredential value, string endpoint)
        {
            if (string.IsNullOrEmpty(endpoint) || value == null || value.version != 1 || value.userId < 0 || value.apiBaseUrl != endpoint
                || (string.IsNullOrEmpty(value.guestSecret) && string.IsNullOrEmpty(value.refreshToken)))
                throw new InvalidDataException("Invalid credential envelope.");
            if (!string.IsNullOrEmpty(value.guestSecret))
            {
                if (value.guestSecret.Length != 43) throw new InvalidDataException("Invalid guest credential.");
                foreach (char c in value.guestSecret)
                    if (!(c >= 'A' && c <= 'Z') && !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '-' && c != '_')
                        throw new InvalidDataException("Invalid guest credential.");
                // 32 bytes encode to 43 Base64Url characters; the last two padding bits must be zero.
                const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
                if ((alphabet.IndexOf(value.guestSecret[42]) & 3) != 0) throw new InvalidDataException("Invalid guest credential.");
            }
        }
        public static byte[] Encode(StoredCredential value, string endpoint)
        {
            Validate(value, endpoint);
            byte[] bytes = Utf8.GetBytes(JsonUtility.ToJson(value));
            if (bytes.Length <= MaximumBytes) return bytes;
            Array.Clear(bytes, 0, bytes.Length);
            throw new InvalidDataException("Credential envelope too large.");
        }
        public static StoredCredential Decode(byte[] bytes, string endpoint)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > MaximumBytes) throw new InvalidDataException("Invalid credential envelope size.");
            try
            {
                var value = JsonUtility.FromJson<StoredCredential>(Utf8.GetString(bytes));
                Validate(value, endpoint);
                return value;
            }
            catch (Exception error) when (error is ArgumentException || error is DecoderFallbackException)
            { throw new InvalidDataException("Invalid credential envelope."); }
        }
    }
}
