using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.User
{
    public sealed class Su : ICommand
    {
        public string Name => "su";
        public string Description => "Baska bir kullaniciya gecer.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length > 1) { UserCommand.Error(context, "Usage: su [username]"); return 1; }
            if (!UserCommand.RequireLogin(context)) return 1;

            string username = args.Length == 0 ? "root" : args[0].ToLowerInvariant();
            if (!UserManager.UserExists(username)) { UserCommand.Error(context, "su: kullanici bulunamadi."); return 1; }

            string password = UserCommand.Password(context, "Password: ");
            if (!UserManager.Login(username, password)) { UserCommand.Error(context, "su: kimlik dogrulamasi basarisiz."); return 1; }

            context.SetWorkingDirectory(UserManager.HomeDirectory);
            context.Write("Switched to " + UserManager.CurrentUser + ".\n");
            return 0;
        }
    }
}