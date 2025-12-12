using System;
using System.Security.Cryptography;
using System.Text;

namespace Intern_Managment.Helpers
{
    public static class ShortUrlEncryptor
    {
        // EXACTLY 32 characters = 32 bytes = 256-bit key
        private static readonly string keyString = "1234567890ABCDEF1234567890ABCDEF";

        private static byte[] KeyBytes => Encoding.UTF8.GetBytes(keyString);

        // Convert 8 bytes to Base62 (0-9, a-z, A-Z) → short, URL-safe
        private static string ToBase62(byte[] input)
        {
            const string chars = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

            ulong value = BitConverter.ToUInt64(input, 0);
            var sb = new StringBuilder();

            while (value > 0)
            {
                sb.Append(chars[(int)(value % 62)]);
                value /= 62;
            }

            if (sb.Length == 0)
                sb.Append('0');

            return sb.ToString();
        }

        // Encrypt string → hash → truncate → Base62 ⇒ short opaque token
        public static string EncryptToken(string data)
        {
            // AES encrypt
            using var aes = Aes.Create();
            aes.Key = KeyBytes;        // ✅ 32-byte key
            aes.GenerateIV();

            using var encryptor = aes.CreateEncryptor();
            var plainBytes = Encoding.UTF8.GetBytes(data);
            var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

            // Hash the encrypted bytes
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(cipherBytes);

            // Take first 8 bytes to keep it short
            var shortened = new byte[8];
            Array.Copy(hash, shortened, 8);

            // Base62 encode -> short token like "X9a2PkQ"
            return ToBase62(shortened);
        }
    }
}
