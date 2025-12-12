using System;
using System.Security.Cryptography;
using System.Text;

namespace Intern_Managment.Helpers
{
    public static class ShortUrlEncryptor
    {
        private static string? _keyString;
        private const string Base62Chars = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

        public static void Configure(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("ShortUrl key is required.");
            _keyString = key;
        }

        private static byte[] KeyBytes =>
            Encoding.UTF8.GetBytes(_keyString ?? throw new InvalidOperationException("ShortUrlEncryptor not configured"));

        private static string ToBase62(byte[] input)
        {
            var arr = new byte[8];
            Array.Copy(input, arr, Math.Min(8, input.Length));

            ulong value = BitConverter.ToUInt64(arr, 0);
            var sb = new StringBuilder();

            while (value > 0)
            {
                sb.Append(Base62Chars[(int)(value % 62)]);
                value /= 62;
            }

            return sb.Length == 0 ? "0" : sb.ToString();
        }

        public static string DeterministicToken(string data)
        {
            using var hmac = new HMACSHA256(KeyBytes);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));

            var trimmed = new byte[8];
            Array.Copy(hash, trimmed, 8);

            return ToBase62(trimmed);
        }
    }
}
