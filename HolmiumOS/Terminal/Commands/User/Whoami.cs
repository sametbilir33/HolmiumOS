using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.User
{
    public sealed class Whoami : ICommand
    {
        public string Name => "whoami";
        public string Description => "Aktif kullaniciyi gosterir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 0) { UserCommand.Error(context, "Usage: whoami"); return 1; }
            if (!UserManager.IsLoggedIn) { UserCommand.Error(context, "whoami: oturum acik degil."); return 1; }
            context.Write(UserManager.CurrentUser + "\n");
            return 0;
        }
    }
}