using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Hostname : ICommand
    {
        public string Name => "hostname";
        public string Description => "Sistem hostname bilgisini gösterir veya değiştirir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0)
            {
                context.Write(HostnameManager.GetHostname() + "\n");
                return 0;
            }

            if (args.Length != 1)
            {
                context.WriteError("Usage: hostname [new-hostname]\n");
                return 1;
            }

            if (!UserManager.IsLoggedIn)
            {
                context.WriteError("hostname: oturum açmalısınız.\n");
                return 1;
            }

            if (!Polkit.IsAuthorized(PolkitActions.ModifyProtectedFiles))
            {
                context.WriteError("hostname: izin reddedildi. sudo kullanin.\n");
                return 1;
            }

            try
            {
                HostnameManager.SetHostname(args[0]);
                context.Write("Hostname changed to " + HostnameManager.GetHostname() + "\n");
                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("hostname: " + ex.Message + "\n");
                return 1;
            }
        }
    }
}