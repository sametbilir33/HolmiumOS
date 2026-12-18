using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.User
{
    public sealed class Logout : ICommand
    {
        public string Name => "logout";
        public string Description => "Mevcut kullanici oturumunu kapatir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0) { UserCommand.Error(context, "Usage: logout"); return 1; }
            if (!UserManager.IsLoggedIn) { UserCommand.Error(context, "logout: oturum zaten kapali."); return 1; }

            UserManager.Logout();
            context.SetWorkingDirectory("/");
            context.Write("Logged out.\n");
            return 0;
        }
    }
}