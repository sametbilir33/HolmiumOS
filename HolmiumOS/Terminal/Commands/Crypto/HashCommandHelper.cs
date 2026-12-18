using System;
using System.IO;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.Crypto
{
    internal static class HashCommandHelper
    {
        public static byte[] ReadInput(CommandContext context, string path)
        {
            if (path == "-")
                return ReadStream(context.StandardInput);

            string resolvedPath = context.ResolvePath(path);

            if (FileSystemManager.IsDeviceFile(resolvedPath))
                throw new IOException("Device files cannot be hashed.");

            return FileSystemManager.ReadBytes(resolvedPath);
        }

        public static byte[] ReadStream(Stream stream)
        {
            using MemoryStream memory = new MemoryStream();
            byte[] buffer = new byte[4096];
            int read;

            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                memory.Write(buffer, 0, read);

            return memory.ToArray();
        }

        public static bool IsValidHex(string value, int length)
        {
            if (value == null || value.Length != length)
                return false;

            foreach (char c in value)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                    return false;

            return true;
        }

        public static bool FixedTimeEqualsHex(string actual, string expected)
        {
            if (actual.Length != expected.Length)
                return false;

            int difference = 0;

            for (int i = 0; i < actual.Length; i++)
                difference |= char.ToUpperInvariant(actual[i]) ^ char.ToUpperInvariant(expected[i]);

            return difference == 0;
        }
    }
}