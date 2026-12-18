using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.System
{
    internal static class PowerCommandHelper
    {
        public static int Execute(CommandContext context, string operation, Action action)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            Polkit.RequestAuthorization(
                PolkitActions.Administrator,
                operation + " islemi en yuksek yonetici yetkisini gerektiriyor.",
                () =>
                {
                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        context.WriteError(operation + ": " + ex.Message + "\n");
                    }
                },
                () => context.WriteError(operation + ": yetkilendirme reddedildi.\n"));

            return 0;
        }
    }
}