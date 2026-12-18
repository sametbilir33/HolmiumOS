using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.User
{
    public sealed class UserAdd : ICommand
    {
        public string Name => "useradd";
        public string Description => "Yeni kullanici hesabi olusturur.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 1) { UserCommand.Error(context, "Usage: useradd username"); return 1; }
            if (!UserCommand.RequireLogin(context)) return 1;
            if (!UserManager.IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers)) { UserCommand.Error(context, "useradd: izin reddedildi. sudo kullanin."); return 1; }

            string username = args[0].ToLowerInvariant();
            if (!UserManager.IsValidUsername(username, out string validationError)) { UserCommand.Error(context, "useradd: " + validationError); return 1; }
            if (UserManager.UserExists(username)) { UserCommand.Error(context, "useradd: kullanici zaten mevcut."); return 1; }

            string password = UserCommand.Password(context, "New password: ");
            if (string.IsNullOrEmpty(password)) { UserCommand.Error(context, "useradd: parola bos olamaz."); return 1; }

            string confirmation = UserCommand.Password(context, "Retype new password: ");
            if (password != confirmation) { UserCommand.Error(context, "useradd: parolalar eslesmiyor."); return 1; }

            if (!UserManager.CreateUser(username, password)) { UserCommand.Error(context, "useradd: kullanici olusturulamadi."); return 1; }

            context.Write("Created user: " + username + "\n");
            return 0;
        }
    }
}