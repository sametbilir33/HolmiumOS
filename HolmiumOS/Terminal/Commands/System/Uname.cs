using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Uname : ICommand
    {
        public string Name => "uname";
        public string Description => "Sistem ve çekirdek bilgilerini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            string system = "HolmiumOS";
            string hostname = HostnameManager.GetHostname();
            string kernel = "Cosmos Gen3";
            string release = "unknown";
            string version = "unknown";

            #if ARCH_ARM64
                string architecture = "aarch64";
            #else
                string architecture = "x86_64";
            #endif

            if (args.Length == 0)
            {
                context.Write(system + "\n");
                return 0;
            }

            foreach (string arg in args)
            {
                if (arg == "-a" || arg == "--all")
                {
                    context.Write(system + " " + hostname + " " + kernel + " " + release + " " + version + " " + architecture + "\n");
                    return 0;
                }

                if (arg == "-s" || arg == "--kernel-name")
                    context.Write(system + "\n");
                else if (arg == "-n" || arg == "--nodename")
                    context.Write(hostname + "\n");
                else if (arg == "-r" || arg == "--kernel-release")
                    context.Write(release + "\n");
                else if (arg == "-v" || arg == "--kernel-version")
                    context.Write(version + "\n");
                else if (arg == "-m" || arg == "--machine")
                    context.Write(architecture + "\n");
                else if (arg == "-o" || arg == "--operating-system")
                    context.Write(system + "\n");
                else if (arg == "--help")
                    context.Write("Usage: uname [OPTION]\n  -a  All information\n  -s  System name\n  -n  Hostname\n  -r  Kernel release\n  -v  Kernel version\n  -m  Machine architecture\n  -o  Operating system\n");
                else
                {
                    context.WriteError("uname: invalid option: " + arg + "\n");
                    return 2;
                }
            }

            return 0;
        }
    }
}