using System;

namespace HolmiumOS.Terminal.Commands.Crypto
{
    public sealed class VerifySha256 : ICommand
    {
        public string Name => "verifysha256";
        public string Description => "Bir dosyanın SHA-256 checksum değerini doğrular.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 2)
            {
                context.WriteError("Usage: verifysha256 <file|-> <hash>\n");
                return 1;
            }

            if (!HashCommandHelper.IsValidHex(args[1], 64))
            {
                context.WriteError("verifysha256: invalid SHA-256 hash.\n");
                return 1;
            }

            try
            {
                byte[] data = HashCommandHelper.ReadInput(context, args[0]);
                string actual = HolmiumOS.Crypto.Sha256.ComputeHash(data);
                bool valid = HashCommandHelper.FixedTimeEqualsHex(actual, args[1]);

                context.Write((args[0] == "-" ? "stdin" : args[0]) + ": " + (valid ? "OK" : "FAILED") + "\n");
                return valid ? 0 : 1;
            }
            catch (Exception ex)
            {
                context.WriteError("verifysha256: " + ex.Message + "\n");
                return 1;
            }
        }
    }
}