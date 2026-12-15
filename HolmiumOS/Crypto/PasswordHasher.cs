
using System;
using System.Security.Cryptography;
using System.Text;

namespace HolmiumOS.Crypto
{
    public static class PasswordHasher
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int Iterations = 2;
        private const int MemoryKiB = 19456;
        private const int Parallelism = 1;
        private const int Version = 19;

        public static string CreateHash(string password)
        {
            if (password == null) throw new ArgumentNullException(nameof(password));

            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);

            try
            {
                byte[] hash = Argon2id.Hash(passwordBytes, salt, Iterations, MemoryKiB, Parallelism, HashSize);

                try
                {
                    return "$argon2id$v=" + Version + "$m=" + MemoryKiB + ",t=" + Iterations + ",p=" + Parallelism + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
                }
                finally
                {
                    Array.Clear(hash, 0, hash.Length);
                }
            }
            finally
            {
                Array.Clear(passwordBytes, 0, passwordBytes.Length);
                Array.Clear(salt, 0, salt.Length);
            }
        }

        public static bool Verify(string password, string storedValue)
        {
            if (password == null || string.IsNullOrEmpty(storedValue)) return false;

            string[] parts = storedValue.Split('$');
            if (parts.Length != 6 || parts[0] != "" || parts[1] != "argon2id" || parts[2] != "v=19" || parts[3] != "m=19456,t=2,p=1") return false;

            byte[] salt;
            byte[] expectedHash;

            try
            {
                salt = Convert.FromBase64String(parts[4]);
                expectedHash = Convert.FromBase64String(parts[5]);
            }
            catch (FormatException)
            {
                return false;
            }

            if (salt.Length != SaltSize || expectedHash.Length != HashSize)
            {
                Array.Clear(salt, 0, salt.Length);
                Array.Clear(expectedHash, 0, expectedHash.Length);
                return false;
            }

            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);

            try
            {
                byte[] actualHash = Argon2id.Hash(passwordBytes, salt, Iterations, MemoryKiB, Parallelism, HashSize);

                try
                {
                    return FixedTimeEquals(actualHash, expectedHash);
                }
                finally
                {
                    Array.Clear(actualHash, 0, actualHash.Length);
                }
            }
            finally
            {
                Array.Clear(passwordBytes, 0, passwordBytes.Length);
                Array.Clear(salt, 0, salt.Length);
                Array.Clear(expectedHash, 0, expectedHash.Length);
            }
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;

            int difference = 0;
            for (int i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];

            return difference == 0;
        }
    }
}
