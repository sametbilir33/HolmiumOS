using HolmiumOS.System;
using System.Threading.Tasks;

namespace HolmiumOS.Terminal.Commands.User
{
    public sealed class Sudo : ICommand
    {
        public string Name => "sudo";
        public string Description => "Bir komutu yonetici yetkisiyle calistirir.";

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0) { UserCommand.Error(context, "Usage: sudo command [arguments...]"); return 1; }
            if (!UserManager.IsLoggedIn) { UserCommand.Error(context, "sudo: once oturum acmalisiniz."); return 1; }

            if (!Polkit.IsAuthorized(PolkitActions.Administrator))
            {
                TaskCompletionSource<bool> authorization = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                Polkit.RequestAuthorization(PolkitActions.Administrator, "sudo komutu: " + args[0], granted => { authorization.TrySetResult(granted); });

                if (!authorization.Task.GetAwaiter().GetResult())
                {
                    UserCommand.Error(context, "sudo: yonetici yetkilendirmesi reddedildi.");
                    return 1;
                }
            }

            return context.ExecuteCommand(args);
        }
    }
}