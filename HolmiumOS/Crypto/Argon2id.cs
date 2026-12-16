using System.Text;

namespace HolmiumOS.Crypto
{
    public static class Argon2id
    {
        private const uint Version = 0x13;
        private const uint Type = 2;
        private const int MaximumMemoryKiB = 65536;
        private const int MaximumParallelism = 16;

        public static byte[] Hash(byte[] password, byte[] salt, int iterations = 2, int memoryKiB = 19456, int parallelism = 1, int outputLength = 32, byte[]? secret = null, byte[]? associatedData = null)
        {
            if (password == null) throw new ArgumentNullException(nameof(password));
            if (salt == null) throw new ArgumentNullException(nameof(salt));
            if (salt.Length < 8) throw new ArgumentException("Salt must contain at least 8 bytes.", nameof(salt));
            if (iterations < 1 || iterations > 10) throw new ArgumentOutOfRangeException(nameof(iterations));
            if (parallelism < 1 || parallelism > MaximumParallelism) throw new ArgumentOutOfRangeException(nameof(parallelism));
            if (memoryKiB < 8 * parallelism || memoryKiB > MaximumMemoryKiB) throw new ArgumentOutOfRangeException(nameof(memoryKiB));
            if (outputLength < 4 || outputLength > 64) throw new ArgumentOutOfRangeException(nameof(outputLength));

            secret = secret ?? Array.Empty<byte>();
            associatedData = associatedData ?? Array.Empty<byte>();

            int memoryBlocks = memoryKiB / (4 * parallelism) * (4 * parallelism);
            int laneLength = memoryBlocks / parallelism;
            int segmentLength = laneLength / 4;

            byte[] h0 = InitialHash(password, salt, secret, associatedData, iterations, memoryKiB, parallelism, outputLength);
            Argon2Block[] memory = new Argon2Block[memoryBlocks];

            try
            {
                for (int i = 0; i < memoryBlocks; i++) memory[i] = new Argon2Block();

                InitializeMemory(memory, h0, parallelism, laneLength);

                for (int pass = 0; pass < iterations; pass++)
                    for (int slice = 0; slice < 4; slice++)
                        for (int lane = 0; lane < parallelism; lane++)
                            FillSegment(memory, pass, slice, lane, iterations, memoryBlocks, parallelism, laneLength, segmentLength);

                Argon2Block finalBlock = new Argon2Block();
                for (int lane = 0; lane < parallelism; lane++)
                {
                    int lastBlockIndex = lane * laneLength + laneLength - 1;
                    for (int word = 0; word < Argon2Block.WordCount; word++)
                        finalBlock.Words[word] ^= memory[lastBlockIndex].Words[word];
                }

                return Argon2Primitives.HPrime(finalBlock.ToBytes(), outputLength);
            }
            finally
            {
                Array.Clear(h0, 0, h0.Length);
                for (int i = 0; i < memory.Length; i++)
                    if (memory[i] != null) Array.Clear(memory[i].Words, 0, memory[i].Words.Length);
            }
        }

        public static byte[] Hash(string password, byte[] salt, int iterations = 2, int memoryKiB = 19456, int parallelism = 1, int outputLength = 32)
        {
            if (password == null) throw new ArgumentNullException(nameof(password));
            return Hash(Encoding.UTF8.GetBytes(password), salt, iterations, memoryKiB, parallelism, outputLength);
        }

        private static byte[] InitialHash(byte[] password, byte[] salt, byte[] secret, byte[] associatedData, int iterations, int memoryKiB, int parallelism, int outputLength)
        {
            List<byte> input = new List<byte>();

            AppendUInt32(input, parallelism);
            AppendUInt32(input, outputLength);
            AppendUInt32(input, memoryKiB);
            AppendUInt32(input, iterations);
            AppendUInt32(input, (int)Version);
            AppendUInt32(input, (int)Type);
            AppendUInt32(input, password.Length);
            input.AddRange(password);
            AppendUInt32(input, salt.Length);
            input.AddRange(salt);
            AppendUInt32(input, secret.Length);
            input.AddRange(secret);
            AppendUInt32(input, associatedData.Length);
            input.AddRange(associatedData);

            return Blake2b.ComputeHash(input.ToArray(), 64);
        }

        private static void InitializeMemory(Argon2Block[] memory, byte[] h0, int parallelism, int laneLength)
        {
            for (int lane = 0; lane < parallelism; lane++)
            {
                for (int block = 0; block < 2; block++)
                {
                    byte[] seed = new byte[h0.Length + 8];
                    Array.Copy(h0, seed, h0.Length);
                    Argon2Primitives.WriteUInt32(seed, h0.Length, (uint)block);
                    Argon2Primitives.WriteUInt32(seed, h0.Length + 4, (uint)lane);

                    byte[] initialBlock = Argon2Primitives.HPrime(seed, 1024);
                    memory[lane * laneLength + block] = Argon2Block.FromBytes(initialBlock);

                    Array.Clear(seed, 0, seed.Length);
                    Array.Clear(initialBlock, 0, initialBlock.Length);
                }
            }
        }

        private static void FillSegment(Argon2Block[] memory, int pass, int slice, int lane, int iterations, int memoryBlocks, int parallelism, int laneLength, int segmentLength)
        {
            bool independentAddressing = pass == 0 && slice < 2;
            int startIndex = pass == 0 && slice == 0 ? 2 : 0;

            ulong[]? addresses = independentAddressing
                ? Argon2Addressing.GenerateAddresses((uint)pass, (uint)lane, (uint)slice, (uint)memoryBlocks, (uint)iterations, Type, segmentLength)
                : null;

            for (int index = startIndex; index < segmentLength; index++)
            {
                int position = slice * segmentLength + index;
                int currentBlockIndex = lane * laneLength + position;
                int previousPosition = position == 0 ? laneLength - 1 : position - 1;
                int previousBlockIndex = lane * laneLength + previousPosition;

                ulong pseudoRandom = independentAddressing
                    ? addresses![index]
                    : memory[previousBlockIndex].Words[0];

                int referenceLane = Argon2Addressing.GetReferenceLane(pseudoRandom, parallelism, lane, pass, slice);
                bool sameLane = referenceLane == lane;

                int referencePosition = Argon2Addressing.GetReferenceIndex(pass, slice, index, sameLane, laneLength, segmentLength, (uint)pseudoRandom);
                int referenceBlockIndex = referenceLane * laneLength + referencePosition;

                Argon2Block.FillBlock(memory[previousBlockIndex], memory[referenceBlockIndex], memory[currentBlockIndex], pass != 0);
            }

            if (addresses != null) Array.Clear(addresses, 0, addresses.Length);
        }

        private static void AppendUInt32(List<byte> target, int value)
        {
            target.Add((byte)value);
            target.Add((byte)(value >> 8));
            target.Add((byte)(value >> 16));
            target.Add((byte)(value >> 24));
        }
    }
}