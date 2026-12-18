using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.User
{
    public sealed class UserDel : ICommand
    {
        public string Name => "userdel";
        public string Description => "Kullanici hesabini ve ev dizinini siler.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length != 1) { UserCommand.Error(context, "Usage: userdel username"); return 1; }
            if (!UserCommand.RequireLogin(context)) return 1;
            if (!UserManager.IsRoot && !Polkit.IsAuthorized(PolkitActions.ManageUsers)) { UserCommand.Error(context, "userdel: izin reddedildi. sudo kullanin."); return 1; }

            string username = args[0].ToLowerInvariant();
            if (username == "root") { UserCommand.Error(context, "userdel: root hesabi silinemez."); return 1; }
            if (!UserManager.UserExists(username)) { UserCommand.Error(context, "userdel: kullanici bulunamadi."); return 1; }

            if (!UserManager.DeleteUser(username)) { UserCommand.Error(context, "userdel: kullanici silinemedi."); return 1; }

            if (!UserManager.IsLoggedIn)
                context.SetWorkingDirectory("/");

            context.Write("Deleted user: " + username + "\n");
            return 0;
        }
    }
}