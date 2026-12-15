namespace HolmiumOS.Crypto
{
    public static class Blake2b
    {
        private static readonly ulong[] Iv =
        {
            0x6A09E667F3BCC908, 0xBB67AE8584CAA73B,
            0x3C6EF372FE94F82B, 0xA54FF53A5F1D36F1,
            0x510E527FADE682D1, 0x9B05688C2B3E6C1F,
            0x1F83D9ABFB41BD6B, 0x5BE0CD19137E2179
        };

        private static readonly byte[,] Sigma =
        {
            { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 },
            { 14, 10, 4, 8, 9, 15, 13, 6, 1, 12, 0, 2, 11, 7, 5, 3 },
            { 11, 8, 12, 0, 5, 2, 15, 13, 10, 14, 3, 6, 7, 1, 9, 4 },
            { 7, 9, 3, 1, 13, 12, 11, 14, 2, 6, 5, 10, 4, 0, 15, 8 },
            { 9, 0, 5, 7, 2, 4, 10, 15, 14, 1, 11, 12, 6, 8, 3, 13 },
            { 2, 12, 6, 10, 0, 11, 8, 3, 4, 13, 7, 5, 15, 14, 1, 9 },
            { 12, 5, 1, 15, 14, 13, 4, 10, 0, 7, 6, 3, 9, 2, 8, 11 },
            { 13, 11, 7, 14, 12, 1, 3, 9, 5, 0, 15, 4, 8, 6, 2, 10 },
            { 6, 15, 14, 9, 11, 3, 0, 8, 12, 2, 13, 7, 1, 4, 10, 5 },
            { 10, 2, 8, 4, 7, 6, 1, 5, 15, 11, 9, 14, 3, 12, 13, 0 },
            { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 },
            { 14, 10, 4, 8, 9, 15, 13, 6, 1, 12, 0, 2, 11, 7, 5, 3 }
        };

        public static byte[] ComputeHash(byte[] input, int outputLength = 64)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (outputLength < 1 || outputLength > 64) throw new ArgumentOutOfRangeException(nameof(outputLength));

            ulong[] h = (ulong[])Iv.Clone();
            h[0] ^= 0x01010000UL ^ (uint)outputLength;

            ulong counter = 0;
            int offset = 0;

            while (input.Length - offset > 128)
            {
                counter += 128;
                Compress(h, input, offset, counter, false);
                offset += 128;
            }

            byte[] finalBlock = new byte[128];
            int remaining = input.Length - offset;
            if (remaining > 0) Array.Copy(input, offset, finalBlock, 0, remaining);
            counter += (ulong)remaining;
            Compress(h, finalBlock, 0, counter, true);

            byte[] output = new byte[outputLength];
            for (int i = 0; i < outputLength; i++)
                output[i] = (byte)(h[i / 8] >> ((i % 8) * 8));

            return output;
        }

        private static void Compress(ulong[] h, byte[] block, int offset, ulong counter, bool last)
        {
            ulong[] m = new ulong[16];
            ulong[] v = new ulong[16];

            for (int i = 0; i < 16; i++)
            {
                int p = offset + i * 8;
                m[i] = (ulong)block[p] | ((ulong)block[p + 1] << 8) | ((ulong)block[p + 2] << 16) | ((ulong)block[p + 3] << 24) |
                       ((ulong)block[p + 4] << 32) | ((ulong)block[p + 5] << 40) | ((ulong)block[p + 6] << 48) | ((ulong)block[p + 7] << 56);
            }

            Array.Copy(h, 0, v, 0, 8);
            Array.Copy(Iv, 0, v, 8, 8);

            v[12] ^= counter;
            if (last) v[14] = ~v[14];

            for (int round = 0; round < 12; round++)
            {
                G(v, 0, 4, 8, 12, m[Sigma[round, 0]], m[Sigma[round, 1]]);
                G(v, 1, 5, 9, 13, m[Sigma[round, 2]], m[Sigma[round, 3]]);
                G(v, 2, 6, 10, 14, m[Sigma[round, 4]], m[Sigma[round, 5]]);
                G(v, 3, 7, 11, 15, m[Sigma[round, 6]], m[Sigma[round, 7]]);
                G(v, 0, 5, 10, 15, m[Sigma[round, 8]], m[Sigma[round, 9]]);
                G(v, 1, 6, 11, 12, m[Sigma[round, 10]], m[Sigma[round, 11]]);
                G(v, 2, 7, 8, 13, m[Sigma[round, 12]], m[Sigma[round, 13]]);
                G(v, 3, 4, 9, 14, m[Sigma[round, 14]], m[Sigma[round, 15]]);
            }

            for (int i = 0; i < 8; i++)
                h[i] ^= v[i] ^ v[i + 8];
        }

        private static void G(ulong[] v, int a, int b, int c, int d, ulong x, ulong y)
        {
            v[a] = unchecked(v[a] + v[b] + x);
            v[d] = RotateRight(v[d] ^ v[a], 32);
            v[c] = unchecked(v[c] + v[d]);
            v[b] = RotateRight(v[b] ^ v[c], 24);
            v[a] = unchecked(v[a] + v[b] + y);
            v[d] = RotateRight(v[d] ^ v[a], 16);
            v[c] = unchecked(v[c] + v[d]);
            v[b] = RotateRight(v[b] ^ v[c], 63);
        }

        private static ulong RotateRight(ulong value, int bits) => (value >> bits) | (value << (64 - bits));
    }
}