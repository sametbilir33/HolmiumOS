using System;
using HolmiumOS.Terminal.Commands.Crypto;

namespace HolmiumOS.Terminal.Commands.Crypto
{
    public sealed class MD5 : ICommand
    {
        public string Name => "md5";
        public string Description => "Dosyaların MD5 checksum değerini hesaplar.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0)
            {
                try
                {
                    byte[] data = HashCommandHelper.ReadStream(context.StandardInput);
                    context.Write(HolmiumOS.Crypto.MD5.ComputeHash(data) + "  -\n");
                    return 0;
                }
                catch (Exception ex)
                {
                    context.WriteError("md5: " + ex.Message + "\n");
                    return 1;
                }
            }

            int exitCode = 0;

            foreach (string path in args)
            {
                try
                {
                    byte[] data = HashCommandHelper.ReadInput(context, path);
                    string hash = HolmiumOS.Crypto.MD5.ComputeHash(data);
                    context.Write(hash + "  " + path + "\n");
                }
                catch (Exception ex)
                {
                    context.WriteError("md5: " + path + ": " + ex.Message + "\n");
                    exitCode = 1;
                }
            }

            return exitCode;
        }
    }
}