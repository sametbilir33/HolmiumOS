namespace HolmiumOS.Crypto
{
    internal sealed class Argon2Block
    {
        public const int WordCount = 128;
        public readonly ulong[] Words = new ulong[WordCount];

        public static void FillBlock(Argon2Block previous, Argon2Block reference, Argon2Block destination, bool withXor)
        {
            if (previous == null) throw new ArgumentNullException(nameof(previous));
            if (reference == null) throw new ArgumentNullException(nameof(reference));
            if (destination == null) throw new ArgumentNullException(nameof(destination));

            ulong[] r = new ulong[WordCount];
            ulong[] z = new ulong[WordCount];

            for (int i = 0; i < WordCount; i++) z[i] = r[i] = previous.Words[i] ^ reference.Words[i];

            for (int i = 0; i < 8; i++) RoundRow(z, i * 16);

            for (int i = 0; i < 8; i++) RoundColumn(z, i * 2);

            for (int i = 0; i < WordCount; i++) destination.Words[i] = r[i] ^ z[i] ^ (withXor ? destination.Words[i] : 0UL);
        }

        private static void RoundRow(ulong[] v, int s)
        {
            G(v, s, s + 4, s + 8, s + 12);
            G(v, s + 1, s + 5, s + 9, s + 13);
            G(v, s + 2, s + 6, s + 10, s + 14);
            G(v, s + 3, s + 7, s + 11, s + 15);
            G(v, s, s + 5, s + 10, s + 15);
            G(v, s + 1, s + 6, s + 11, s + 12);
            G(v, s + 2, s + 7, s + 8, s + 13);
            G(v, s + 3, s + 4, s + 9, s + 14);
        }

        private static void RoundColumn(ulong[] v, int s)
        {
            int[] x = { s, s + 1, s + 16, s + 17, s + 32, s + 33, s + 48, s + 49, s + 64, s + 65, s + 80, s + 81, s + 96, s + 97, s + 112, s + 113 };

            G(v, x[0], x[4], x[8], x[12]);
            G(v, x[1], x[5], x[9], x[13]);
            G(v, x[2], x[6], x[10], x[14]);
            G(v, x[3], x[7], x[11], x[15]);
            G(v, x[0], x[5], x[10], x[15]);
            G(v, x[1], x[6], x[11], x[12]);
            G(v, x[2], x[7], x[8], x[13]);
            G(v, x[3], x[4], x[9], x[14]);
        }

        private static void G(ulong[] v, int a, int b, int c, int d)
        {
            v[a] = BlaMka(v[a], v[b]);
            v[d] = RotateRight(v[d] ^ v[a], 32);
            v[c] = BlaMka(v[c], v[d]);
            v[b] = RotateRight(v[b] ^ v[c], 24);
            v[a] = BlaMka(v[a], v[b]);
            v[d] = RotateRight(v[d] ^ v[a], 16);
            v[c] = BlaMka(v[c], v[d]);
            v[b] = RotateRight(v[b] ^ v[c], 63);
        }

        private static ulong BlaMka(ulong x, ulong y) => unchecked(x + y + 2UL * (uint)x * (uint)y);

        private static ulong RotateRight(ulong value, int bits) => (value >> bits) | (value << (64 - bits));

        public byte[] ToBytes()
        {
            byte[] result = new byte[WordCount * 8];
            for (int i = 0; i < WordCount; i++) Argon2Primitives.WriteUInt64(result, i * 8, Words[i]);
            return result;
        }

        public static Argon2Block FromBytes(byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.Length != WordCount * 8) throw new ArgumentException("Argon2 block must be exactly 1024 bytes.", nameof(data));

            Argon2Block block = new Argon2Block();
            for (int i = 0; i < WordCount; i++) block.Words[i] = Argon2Primitives.ReadUInt64(data, i * 8);
            return block;
        }
    }
}