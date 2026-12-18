namespace HolmiumOS.Terminal.Commands.User
{
    internal static class UserCommand
    {
        public static void Error(CommandContext context, string message) => context.WriteError(message + "\n");
        public static string Prompt(CommandContext context, string message, bool echo = true) { context.Write(message); return context.ReadLine(echo, echo); }
        public static string Password(CommandContext context, string message) { context.Write(message); return context.ReadLine(false, false); }
        public static bool RequireLogin(CommandContext context) { if (HolmiumOS.System.UserManager.IsLoggedIn) return true; Error(context, "Bu komut icin oturum acmalisiniz."); return false; }
    }
}