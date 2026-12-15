using System.Text;

namespace HolmiumOS.Crypto
{
    public static class Sha256
    {
        private static readonly uint[] K =
        {
            0x428A2F98, 0x71374491, 0xB5C0FBCF, 0xE9B5DBA5, 0x3956C25B, 0x59F111F1, 0x923F82A4, 0xAB1C5ED5,
            0xD807AA98, 0x12835B01, 0x243185BE, 0x550C7DC3, 0x72BE5D74, 0x80DEB1FE, 0x9BDC06A7, 0xC19BF174,
            0xE49B69C1, 0xEFBE4786, 0x0FC19DC6, 0x240CA1CC, 0x2DE92C6F, 0x4A7484AA, 0x5CB0A9DC, 0x76F988DA,
            0x983E5152, 0xA831C66D, 0xB00327C8, 0xBF597FC7, 0xC6E00BF3, 0xD5A79147, 0x06CA6351, 0x14292967,
            0x27B70A85, 0x2E1B2138, 0x4D2C6DFC, 0x53380D13, 0x650A7354, 0x766A0ABB, 0x81C2C92E, 0x92722C85,
            0xA2BFE8A1, 0xA81A664B, 0xC24B8B70, 0xC76C51A3, 0xD192E819, 0xD6990624, 0xF40E3585, 0x106AA070,
            0x19A4C116, 0x1E376C08, 0x2748774C, 0x34B0BCB5, 0x391C0CB3, 0x4ED8AA4A, 0x5B9CCA4F, 0x682E6FF3,
            0x748F82EE, 0x78A5636F, 0x84C87814, 0x8CC70208, 0x90BEFFFA, 0xA4506CEB, 0xBEF9A3F7, 0xC67178F2
        };

        public static string hash(byte[] data) => ComputeHash(data);
        public static string hash(string data) => ComputeHash(Encoding.UTF8.GetBytes(data));
        public static string Hash(byte[] data) => ComputeHash(data);
        public static string Hash(string data) => ComputeHash(Encoding.UTF8.GetBytes(data));

        public static string ComputeHash(byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            uint[] h = { 0x6A09E667, 0xBB67AE85, 0x3C6EF372, 0xA54FF53A, 0x510E527F, 0x9B05688C, 0x1F83D9AB, 0x5BE0CD19 };
            ulong bitLength = (ulong)data.Length * 8;
            int paddedLength = (data.Length + 9 + 63) / 64 * 64;
            byte[] padded = new byte[paddedLength];
            Array.Copy(data, padded, data.Length);
            padded[data.Length] = 0x80;

            for (int i = 0; i < 8; i++)
                padded[paddedLength - 1 - i] = (byte)(bitLength >> (i * 8));

            uint[] w = new uint[64];

            for (int offset = 0; offset < paddedLength; offset += 64)
            {
                for (int i = 0; i < 16; i++)
                {
                    int j = offset + i * 4;
                    w[i] = ((uint)padded[j] << 24) | ((uint)padded[j + 1] << 16) | ((uint)padded[j + 2] << 8) | padded[j + 3];
                }

                for (int i = 16; i < 64; i++)
                {
                    uint s0 = RotateRight(w[i - 15], 7) ^ RotateRight(w[i - 15], 18) ^ (w[i - 15] >> 3);
                    uint s1 = RotateRight(w[i - 2], 17) ^ RotateRight(w[i - 2], 19) ^ (w[i - 2] >> 10);
                    w[i] = unchecked(w[i - 16] + s0 + w[i - 7] + s1);
                }

                uint a = h[0], b = h[1], c = h[2], d = h[3], e = h[4], f = h[5], g = h[6], hh = h[7];

                for (int i = 0; i < 64; i++)
                {
                    uint s1 = RotateRight(e, 6) ^ RotateRight(e, 11) ^ RotateRight(e, 25);
                    uint ch = (e & f) ^ (~e & g);
                    uint temp1 = unchecked(hh + s1 + ch + K[i] + w[i]);
                    uint s0 = RotateRight(a, 2) ^ RotateRight(a, 13) ^ RotateRight(a, 22);
                    uint maj = (a & b) ^ (a & c) ^ (b & c);
                    uint temp2 = unchecked(s0 + maj);
                    hh = g;
                    g = f;
                    f = e;
                    e = unchecked(d + temp1);
                    d = c;
                    c = b;
                    b = a;
                    a = unchecked(temp1 + temp2);
                }

                h[0] = unchecked(h[0] + a);
                h[1] = unchecked(h[1] + b);
                h[2] = unchecked(h[2] + c);
                h[3] = unchecked(h[3] + d);
                h[4] = unchecked(h[4] + e);
                h[5] = unchecked(h[5] + f);
                h[6] = unchecked(h[6] + g);
                h[7] = unchecked(h[7] + hh);
            }

            StringBuilder result = new StringBuilder(64);
            foreach (uint value in h) result.Append(value.ToString("x8"));
            return result.ToString().ToUpperInvariant();
        }

        private static uint RotateRight(uint value, int bits) => (value >> bits) | (value << (32 - bits));
    }
}