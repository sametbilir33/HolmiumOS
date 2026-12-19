using System.Threading.Tasks;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.System
{
    internal static class PowerCommandHelper
    {
        public static int Execute(CommandContext context, string operation, Action action)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            if (action == null)
                throw new ArgumentNullException(nameof(action));

            TaskCompletionSource<int> completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            Polkit.RequestAuthorization(
                PolkitActions.Administrator,
                operation + " islemi en yuksek yonetici yetkisini gerektiriyor.",
                granted =>
                {
                    int exitCode = 1;

                    try
                    {
                        if (!granted)
                        {
                            context.WriteError(operation + ": yetkilendirme reddedildi.\n");
                            return;
                        }

                        action();
                        exitCode = 0;
                    }
                    catch (Exception ex)
                    {
                        context.WriteError(operation + ": " + ex.Message + "\n");
                    }
                    finally
                    {
                        completion.TrySetResult(exitCode);
                    }
                });

            return completion.Task.GetAwaiter().GetResult();
        }
    }
}