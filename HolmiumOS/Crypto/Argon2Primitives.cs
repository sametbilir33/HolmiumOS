namespace HolmiumOS.Crypto
{
    internal static class Argon2Primitives
    {
        public static byte[] HPrime(byte[] input, int outputLength)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (outputLength < 1) throw new ArgumentOutOfRangeException(nameof(outputLength));

            byte[] prefixed = new byte[4 + input.Length];
            WriteUInt32(prefixed, 0, (uint)outputLength);
            Array.Copy(input, 0, prefixed, 4, input.Length);

            if (outputLength <= 64)
                return Blake2b.ComputeHash(prefixed, outputLength);

            int r = (outputLength + 31) / 32 - 2;
            byte[] result = new byte[outputLength];
            byte[] value = Blake2b.ComputeHash(prefixed, 64);
            int offset = 0;

            for (int i = 0; i < r; i++)
            {
                Array.Copy(value, 0, result, offset, 32);
                offset += 32;
                if (i < r - 1) value = Blake2b.ComputeHash(value, 64);
            }

            byte[] finalBlock = Blake2b.ComputeHash(value, outputLength - offset);
            Array.Copy(finalBlock, 0, result, offset, finalBlock.Length);
            return result;
        }

        public static void WriteUInt32(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }

        public static uint ReadUInt32(byte[] buffer, int offset)
        {
            return (uint)(buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24));
        }

        public static ulong ReadUInt64(byte[] buffer, int offset)
        {
            return (ulong)buffer[offset] | ((ulong)buffer[offset + 1] << 8) | ((ulong)buffer[offset + 2] << 16) | ((ulong)buffer[offset + 3] << 24) | ((ulong)buffer[offset + 4] << 32) | ((ulong)buffer[offset + 5] << 40) | ((ulong)buffer[offset + 6] << 48) | ((ulong)buffer[offset + 7] << 56);
        }

        public static void WriteUInt64(byte[] buffer, int offset, ulong value)
        {
            for (int i = 0; i < 8; i++) buffer[offset + i] = (byte)(value >> (i * 8));
        }
    }
}