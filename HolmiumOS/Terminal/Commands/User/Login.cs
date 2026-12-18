using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.User
{
    public sealed class Login : ICommand
    {
        public string Name => "login";
        public string Description => "Kullanici oturumu acar.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length > 1) { UserCommand.Error(context, "Usage: login [username]"); return 1; }
            string username = args.Length == 1 ? args[0] : UserCommand.Prompt(context, "login: ");
            string password = UserCommand.Password(context, "Password: ");

            if (!UserManager.Login(username, password))
            {
                UserCommand.Error(context, "login: kimlik dogrulamasi basarisiz.");
                return 1;
            }

            context.SetWorkingDirectory(UserManager.HomeDirectory);
            context.Write("Welcome, " + UserManager.CurrentUser + "!\n");
            return 0;
        }
    }
}