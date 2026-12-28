using HolmiumOS.Terminal.Commands.VFS;
using HolmiumOS.Terminal.Commands.Shell;
using HolmiumOS.Terminal.Commands.User;
using HolmiumOS.Terminal.Commands.Crypto;
using HolmiumOS.Terminal.Commands.System;
using HolmiumOS.Terminal.Commands.Fun;
using HolmiumOS.Terminal.Commands.Network;
using HolmiumOS.Terminal.Commands.Storage;
using HolmiumOS.Terminal.Commands.PackageManager;
using HolmiumOS.Drivers.ELF.Integration;

namespace HolmiumOS.Terminal.Commands
{
    public sealed class CommandRegistry
    {
        private readonly Dictionary<string, ICommand> _commands = new Dictionary<string, ICommand>(StringComparer.OrdinalIgnoreCase);

        public void Register(ICommand command)
        {
            if (command == null)
                throw new ArgumentNullException(nameof(command));

            if (string.IsNullOrWhiteSpace(command.Name))
                throw new ArgumentException("Command name cannot be empty.", nameof(command));

            _commands[command.Name] = command;
        }

        public bool TryGet(string name, out ICommand? command)
        {
            if (_commands.TryGetValue(name, out command))
                return true;

            if (name.EndsWith(".sh", StringComparison.OrdinalIgnoreCase))
            {
                command = new BashScriptCommand(name);
                return true;
            }

            if (name.EndsWith(".elf", StringComparison.OrdinalIgnoreCase))
            {
                command = new ElfCommand(name);
                return true;
            }

            command = null;
            return false;
        }

        public IEnumerable<ICommand> GetAll()
        {
            return _commands.Values;
        }

        public static CommandRegistry CreateDefault()
        {
            CommandRegistry registry = new CommandRegistry();

            registry.Register(new Head());
            registry.Register(new Cat());
            registry.Register(new Cd());
            registry.Register(new Ls());
            registry.Register(new Mkdir());
            registry.Register(new Rm());
            registry.Register(new Rmdir());
            registry.Register(new Pwd());
            registry.Register(new Touch());
            registry.Register(new Cp());
            registry.Register(new Mv());
            registry.Register(new Echo());
            registry.Register(new Clear());
            registry.Register(new Stat());
            registry.Register(new Du());
            registry.Register(new Lsblk());
            registry.Register(new Wc());
            registry.Register(new Whoami());
            registry.Register(new Login());
            registry.Register(new Logout());
            registry.Register(new Passwd());
            registry.Register(new Su());
            registry.Register(new Sudo());
            registry.Register(new UserAdd());
            registry.Register(new UserDel());
            registry.Register(new MD5());
            registry.Register(new Sha256());
            registry.Register(new VerifyMD5());
            registry.Register(new VerifySha256());
            registry.Register(new Hostname());
            registry.Register(new Date());
            registry.Register(new Fetch());
            registry.Register(new Pause());
            registry.Register(new Reboot());
            registry.Register(new Shutdown());
            registry.Register(new Halt());
            registry.Register(new Yes());
            registry.Register(new Cowsay());
            registry.Register(new Curl());
            registry.Register(new Wget());
            registry.Register(new Ping());
            registry.Register(new Ip());
            registry.Register(new Netstat());
            registry.Register(new Nslookup());
            registry.Register(new Nc());
            registry.Register(new Uname());
            registry.Register(new Uptime());
            registry.Register(new Free());
            registry.Register(new Tee());
            registry.Register(new VFS.File());
            registry.Register(new Basename());
            registry.Register(new Dirname());
            registry.Register(new Realpath());
            registry.Register(new Mount());
            registry.Register(new Umount());
            registry.Register(new Sync());
            registry.Register(new Blkid());
            registry.Register(new Fdisk());
            registry.Register(new Env());
            registry.Register(new Printenv());
            registry.Register(new Sleep());
            registry.Register(new Watch());
            registry.Register(new Export());
            registry.Register(new Unset());
            registry.Register(new Tail());
            registry.Register(new Uniq());
            registry.Register(new Cut());
            registry.Register(new Sort());
            registry.Register(new Grep());
            registry.Register(new Find());
            registry.Register(new Diff());
            registry.Register(new Sed());
            registry.Register(new Awk());
            registry.Register(new Tr());
            registry.Register(new Tree());
            registry.Register(new More());
            registry.Register(new Df());
            registry.Register(new Cmatrix());
            registry.Register(new Sl());
            registry.Register(new Starfield());
            registry.Register(new Pipes());
            registry.Register(new Hpm());
            registry.Register(new BashScriptCommand("bash"));
            registry.Register(new BashScriptCommand("sh"));

            return registry;
        }
    }
}