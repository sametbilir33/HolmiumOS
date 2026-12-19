using System.Collections.Generic;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.VFS
{
    public sealed class Tee : ICommand
    {
        public string Name => "tee";
        public string Description => "Standart girdiyi ekrana ve dosyalara yazar.";

        public int Execute(CommandContext context, string[] args)
        {
            bool append = false;
            bool parseOptions = true;
            List<string> paths = new List<string>();

            foreach (string arg in args)
            {
                if (parseOptions && arg == "--")
                {
                    parseOptions = false;
                    continue;
                }

                if (parseOptions && (arg == "-a" || arg == "--append"))
                {
                    append = true;
                    continue;
                }

                if (parseOptions && arg == "--help")
                {
                    context.Write("Usage: tee [OPTION]... [FILE]...\n");
                    context.Write("  -a, --append   Append to files instead of overwriting\n");
                    context.Write("      --help     Display this help and exit\n");
                    return 0;
                }

                if (parseOptions && arg.StartsWith("-", global::System.StringComparison.Ordinal) && arg != "-")
                {
                    VfsCommand.Error(context, "tee: unknown option: " + arg);
                    return 2;
                }

                paths.Add(arg);
            }

            List<global::System.IO.Stream> files = new List<global::System.IO.Stream>();
            bool failed = false;

            try
            {
                foreach (string path in paths)
                {
                    try
                    {
                        global::System.IO.Stream file = FileSystemManager.OpenStream(path, append ? global::System.IO.FileMode.Append : global::System.IO.FileMode.Create, global::System.IO.FileAccess.Write, context.WorkingDirectory);
                        files.Add(file);
                    }
                    catch (global::System.Exception ex)
                    {
                        VfsCommand.Error(context, "tee: " + path + ": " + ex.Message);
                        failed = true;
                    }
                }

                byte[] buffer = new byte[4096];
                int read;

                while (true)
                {
                    context.ThrowIfCancellationRequested();
                    read = context.StandardInput.Read(buffer, 0, buffer.Length);
                    if (read <= 0) break;

                    context.StandardOutput.Write(buffer, 0, read);
                    context.StandardOutput.Flush();

                    for (int i = files.Count - 1; i >= 0; i--)
                    {
                        try
                        {
                            files[i].Write(buffer, 0, read);
                            files[i].Flush();
                        }
                        catch (global::System.Exception ex)
                        {
                            VfsCommand.Error(context, "tee: write error: " + ex.Message);
                            failed = true;
                            files[i].Dispose();
                            files.RemoveAt(i);
                        }
                    }
                }

                return failed ? 1 : 0;
            }
            catch (global::System.Exception ex)
            {
                VfsCommand.Error(context, "tee: " + ex.Message);
                return 1;
            }
            finally
            {
                foreach (global::System.IO.Stream file in files)
                {
                    try { file.Dispose(); }
                    catch { }
                }
            }
        }
    }
}