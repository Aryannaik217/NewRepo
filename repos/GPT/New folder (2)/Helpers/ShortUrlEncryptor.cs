using System;
using System.Security.Cryptography;
using System.Text;

namespace Intern_Managment.Helpers
{
    /// <summary>
    /// Central short url encryptor. Provides Encrypt/Decrypt and token-style wrappers.
    /// URL-safe base64 is used ( + -> -, / -> _, padding removed ).
    /// </summary>
    public static class ShortUrlEncryptor
    {
        // NOTE: choose secure key/iv for production and store them in config or KeyVault.
        // Key length must be 16/24/32 bytes (AES-128/192/256). IV must be 16 bytes.
        private static readonly byte[] Key = Encoding.UTF8.GetBytes("X9@1!bC4dE6gH8jK"); // 16 bytes
        private static readonly byte[] IV = Encoding.UTF8.GetBytes("1A2B3C4D5E6F7G8H"); // 16 bytes

        private static string ToUrlSafeBase64(byte[] bytes)
        {
            return Convert.ToBase64String(bytes)
                          .Replace("+", "-")
                          .Replace("/", "_")
                          .Replace("=", "");
        }

        private static byte[] FromUrlSafeBase64(string safe)
        {
            // reverse URL-safe changes and re-pad
            string s = safe.Replace("-", "+").Replace("_", "/");
            int mod = s.Length % 4;
            if (mod > 0) s += new string('=', 4 - mod);
            return Convert.FromBase64String(s);
        }

        public static string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) throw new ArgumentNullException(nameof(plainText));

            using (Aes aes = Aes.Create())
            {
                aes.Key = Key;
                aes.IV = IV;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;

                var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
                byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
                byte[] cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
                return ToUrlSafeBase64(cipherBytes);
            }
        }

        public static string Decrypt(string cipherText)
        {
            if (string.IsNullOrEmpty(cipherText)) throw new ArgumentNullException(nameof(cipherText));

            byte[] cipherBytes = FromUrlSafeBase64(cipherText);
            using (Aes aes = Aes.Create())
            {
                aes.Key = Key;
                aes.IV = IV;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;

                var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
                byte[] plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
                return Encoding.UTF8.GetString(plainBytes);
            }
        }

        //
        // Convenience token-style wrappers used by other code (EncryptToken / DecryptToken).
        // They simply call Encrypt/Decrypt but provide clearer method names if you used those.
        //
        public static string EncryptToken(string plain) => Encrypt(plain);
        public static string DecryptToken(string token) => Decrypt(token);
    }
}
