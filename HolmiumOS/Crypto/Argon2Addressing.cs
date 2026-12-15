namespace HolmiumOS.Crypto
{
    internal static class Argon2Addressing
    {
        public static Argon2Block GenerateAddressBlock(Argon2Block input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));

            Argon2Block zero = new Argon2Block();
            Argon2Block address = new Argon2Block();

            Argon2Block.FillBlock(zero, input, address, false);
            Argon2Block.FillBlock(zero, address, address, false);

            return address;
        }

        public static ulong[] GenerateAddresses(uint pass, uint lane, uint slice, uint memoryBlocks, uint iterations, uint type, int segmentLength)
        {
            if (segmentLength < 1) throw new ArgumentOutOfRangeException(nameof(segmentLength));

            Argon2Block input = new Argon2Block();
            input.Words[0] = pass;
            input.Words[1] = lane;
            input.Words[2] = slice;
            input.Words[3] = memoryBlocks;
            input.Words[4] = iterations;
            input.Words[5] = type;

            ulong[] addresses = new ulong[segmentLength];
            int startIndex = pass == 0 && slice == 0 ? 2 : 0;
            ulong counter = 0;
            Argon2Block addressBlock = new Argon2Block();

            if (startIndex != 0)
            {
                input.Words[6] = ++counter;
                addressBlock = GenerateAddressBlock(input);
            }

            for (int i = startIndex; i < segmentLength; i++)
            {
                if (i % Argon2Block.WordCount == 0)
                {
                    input.Words[6] = ++counter;
                    addressBlock = GenerateAddressBlock(input);
                }

                addresses[i] = addressBlock.Words[i % Argon2Block.WordCount];
            }

            return addresses;
        }

        public static int GetReferenceLane(ulong pseudoRandom, int laneCount, int currentLane, int pass, int slice)
        {
            if (laneCount < 1) throw new ArgumentOutOfRangeException(nameof(laneCount));

            if (pass == 0 && slice == 0)
                return currentLane;

            return (int)((pseudoRandom >> 32) % (uint)laneCount);
        }

        public static int GetReferenceIndex(int pass, int slice, int index, bool sameLane, int laneLength, int segmentLength, uint pseudoRandom)
        {
            if (pass < 0 || pass >= int.MaxValue) throw new ArgumentOutOfRangeException(nameof(pass));
            if (slice < 0 || slice > 3) throw new ArgumentOutOfRangeException(nameof(slice));
            if (index < 0 || index >= segmentLength) throw new ArgumentOutOfRangeException(nameof(index));
            if (laneLength < 4 || segmentLength < 1) throw new ArgumentOutOfRangeException(nameof(laneLength));

            long referenceAreaSize;

            if (pass == 0)
            {
                if (slice == 0)
                    referenceAreaSize = index - 1;
                else if (sameLane)
                    referenceAreaSize = (long)slice * segmentLength + index - 1;
                else
                    referenceAreaSize = (long)slice * segmentLength + (index == 0 ? -1 : 0);
            }
            else
            {
                if (sameLane)
                    referenceAreaSize = (long)laneLength - segmentLength + index - 1;
                else
                    referenceAreaSize = (long)laneLength - segmentLength + (index == 0 ? -1 : 0);
            }

            if (referenceAreaSize <= 0)
                throw new InvalidOperationException("Invalid Argon2 reference area.");

            ulong relativePosition = pseudoRandom;
            relativePosition = (relativePosition * relativePosition) >> 32;
            relativePosition = (ulong)referenceAreaSize - 1 - (((ulong)referenceAreaSize * relativePosition) >> 32);

            int startPosition = pass == 0 ? 0 : (slice == 3 ? 0 : (slice + 1) * segmentLength);
            return (startPosition + (int)relativePosition) % laneLength;
        }
    }
}