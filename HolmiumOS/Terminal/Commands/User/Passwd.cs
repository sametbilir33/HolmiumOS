using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.User
{
    public sealed class Passwd : ICommand
    {
        public string Name => "passwd";
        public string Description => "Kullanici parolasini degistirir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length > 1) { UserCommand.Error(context, "Usage: passwd [username]"); return 1; }
            if (!UserCommand.RequireLogin(context)) return 1;

            string username = args.Length == 0 ? UserManager.CurrentUser : args[0].ToLowerInvariant();
            bool changingOther = !username.Equals(UserManager.CurrentUser, StringComparison.OrdinalIgnoreCase);

            if (!UserManager.UserExists(username)) { UserCommand.Error(context, "passwd: kullanici bulunamadi."); return 1; }
            if (changingOther && !UserManager.IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers)) { UserCommand.Error(context, "passwd: izin reddedildi."); return 1; }

            if (!changingOther)
            {
                string currentPassword = UserCommand.Password(context, "Current password: ");
                if (!UserManager.VerifyPassword(username, currentPassword)) { UserCommand.Error(context, "passwd: mevcut parola hatali."); return 1; }
            }

            string newPassword = UserCommand.Password(context, "New password: ");
            if (string.IsNullOrEmpty(newPassword)) { UserCommand.Error(context, "passwd: parola bos olamaz."); return 1; }

            string confirmation = UserCommand.Password(context, "Retype new password: ");
            if (newPassword != confirmation) { UserCommand.Error(context, "passwd: parolalar eslesmiyor."); return 1; }

            if (!UserManager.ChangePassword(username, newPassword)) { UserCommand.Error(context, "passwd: parola degistirilemedi."); return 1; }

            context.Write("passwd: password updated successfully.\n");
            return 0;
        }
    }
}