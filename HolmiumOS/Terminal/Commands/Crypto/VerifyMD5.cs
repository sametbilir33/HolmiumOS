using System;

namespace HolmiumOS.Terminal.Commands.Crypto
{
    public sealed class VerifyMD5 : ICommand
    {
        public string Name => "verifymd5";
        public string Description => "Bir dosyanın MD5 checksum değerini doğrular.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 2)
            {
                context.WriteError("Usage: verifymd5 <file|-> <hash>\n");
                return 1;
            }

            if (!HashCommandHelper.IsValidHex(args[1], 32))
            {
                context.WriteError("verifymd5: invalid MD5 hash.\n");
                return 1;
            }

            try
            {
                byte[] data = HashCommandHelper.ReadInput(context, args[0]);
                string actual = HolmiumOS.Crypto.MD5.ComputeHash(data);
                bool valid = HashCommandHelper.FixedTimeEqualsHex(actual, args[1]);

                context.Write((args[0] == "-" ? "stdin" : args[0]) + ": " + (valid ? "OK" : "FAILED") + "\n");
                return valid ? 0 : 1;
            }
            catch (Exception ex)
            {
                context.WriteError("verifymd5: " + ex.Message + "\n");
                return 1;
            }
        }
    }
}