using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Tree : ICommand
    {
        public string Name => "tree";
        public string Description => "Dizin yapısını ağaç şeklinde gösterir.";

        private CommandContext _context = null!;
        private int _maxDepth;
        private bool _showFiles;
        private int _count;

        public int Execute(CommandContext context, string[] args)
        {
            string path = context.WorkingDirectory;
            _maxDepth = int.MaxValue;
            _showFiles = true;
            _count = 0;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-L" && i + 1 < args.Length && int.TryParse(args[++i], out int depth) && depth >= 0)
                    _maxDepth = depth;
                else if (args[i] == "-d")
                    _showFiles = false;
                else if (args[i].StartsWith("-"))
                {
                    context.WriteError("Usage: tree [-L depth] [-d] [path]\n");
                    return 1;
                }
                else
                    path = context.ResolvePath(args[i]);
            }

            try
            {
                if (!FileSystemManager.DirectoryExists(path))
                {
                    context.WriteError("tree: directory not found: " + path + "\n");
                    return 1;
                }

                _context = context;
                context.Write(path + "\n");
                PrintDirectory(path, "", 0);
                context.Write("\n" + _count + " entries\n");
                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("tree: " + ex.Message + "\n");
                return 1;
            }
        }

        private void PrintDirectory(string path, string prefix, int depth)
        {
            if (depth >= _maxDepth)
                return;

            string[] directories = FileSystemManager.GetDirectories(path);
            string[] files = _showFiles ? FileSystemManager.GetFiles(path) : Array.Empty<string>();

            var entries = new List<(string Path, bool IsDirectory)>();

            foreach (string dir in directories)
                entries.Add((dir, true));

            foreach (string file in files)
                entries.Add((file, false));

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                bool last = i == entries.Count - 1;
                string name = entry.Path.TrimEnd('/');
                int separator = name.LastIndexOf('/');
                if (separator >= 0)
                    name = name.Substring(separator + 1);

                _context.Write(prefix + (last ? "└── " : "├── ") + name + (entry.IsDirectory ? "/" : "") + "\n");
                _count++;

                if (entry.IsDirectory)
                    PrintDirectory(entry.Path, prefix + (last ? "    " : "│   "), depth + 1);
            }
        }
    }
}