using System;
using System.Security.Cryptography;

namespace FYP.CardContent
{
    /// <summary>FYP catalog artifact identity: first 128 bits of SHA-256 over published catalog bytes; not Addressables .hash.</summary>
    public static class CatalogArtifactHash
    {
        public static string Compute(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(bytes);
                char[] text = new char[32];
                const string hex = "0123456789abcdef";
                for (int index = 0; index < 16; index++) { text[index * 2] = hex[digest[index] >> 4]; text[index * 2 + 1] = hex[digest[index] & 15]; }
                return new string(text);
            }
        }
    }
}
