using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class Find : ICommand
    {
        public string Name => "find";
        public string Description => "Dosya ve klasörleri ada göre arar.";

        public int Execute(CommandContext context, string[] args)
        {
            string root = ".";
            string pattern = "*";
            int i = 0;

            if (i < args.Length && args[i] != "-name") root = args[i++];

            if (i < args.Length && args[i] == "-name" && i + 1 < args.Length)
            {
                pattern = args[i + 1];
                i += 2;
            }

            if (i != args.Length)
            {
                context.WriteError("Usage: find [path] [-name pattern]\n");
                return 1;
            }

            try
            {
                var pending = new Stack<string>();
                pending.Push(context.ResolvePath(root));

                while (pending.Count > 0)
                {
                    context.ThrowIfCancellationRequested();
                    string directory = pending.Pop();

                    foreach (string file in FileSystemManager.GetFiles(directory))
                    {
                        string name = Path.GetFileName(file);
                        if (Matches(name, pattern)) context.Write(file + "\n");
                    }

                    foreach (string subdirectory in FileSystemManager.GetDirectories(directory))
                    {
                        string name = Path.GetFileName(subdirectory.TrimEnd('/', '\\'));
                        if (Matches(name, pattern)) context.Write(subdirectory + "\n");
                        pending.Push(subdirectory);
                    }
                }

                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("find: " + ex.Message + "\n");
                return 1;
            }
        }

        private static bool Matches(string value, string pattern)
        {
            int v = 0, p = 0, star = -1, retry = -1;

            while (v < value.Length)
            {
                if (p < pattern.Length && (pattern[p] == '?' || char.ToLowerInvariant(pattern[p]) == char.ToLowerInvariant(value[v]))) { p++; v++; }
                else if (p < pattern.Length && pattern[p] == '*') { star = p++; retry = v; }
                else if (star >= 0) { p = star + 1; v = ++retry; }
                else return false;
            }

            while (p < pattern.Length && pattern[p] == '*') p++;
            return p == pattern.Length;
        }
    }
}