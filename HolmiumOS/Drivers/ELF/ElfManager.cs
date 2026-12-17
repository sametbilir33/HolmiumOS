using HolmiumOS.System;

namespace HolmiumOS.Drivers.ELF
{
    public sealed class ElfResult
    {
        public int ExitCode;
        public string? Error;
    }

    public static class ElfManager
    {
        private static bool _running;

        public static bool IsElf(string path)
        {
            string full = FileSystemManager.ResolvePath(path);
            if (!FileSystemManager.FileExists(full))
                return false;

            byte[] b = FileSystemManager.ReadBytes(full);
            return b != null && b.Length >= 64 &&
                   b[0] == 0x7F && b[1] == (byte)'E' &&
                   b[2] == (byte)'L' && b[3] == (byte)'F';
        }

        public static ElfResult Execute(string path, string[] args)
        {
            if (_running)
                return Fail("Zaten bir ELF çalışıyor.");

            if (!IsElf(path))
                return Fail("Dosya yok veya ELF64 değil: " + path);

            string full = FileSystemManager.ResolvePath(path);
            Elf64? elf = null;
            _running = true;

            try
            {
                elf = new Elf64(FileSystemManager.ReadBytes(full), full);

                string[] argv = new string[(args?.Length ?? 0) + 1];
                argv[0] = full;
                for (int i = 1; i < argv.Length; i++)
                    argv[i] = args![i - 1];
                ElfArgs.SetArgs(argv);

                elf.LoadAndExecuteElf();
                return new ElfResult { ExitCode = elf.ExitCode, Error = elf.LastError };
            }
            catch (Exception ex)
            {
                return Fail(ex.Message);
            }
            finally
            {
                elf?.FreeElf();
                _running = false;
            }
        }

        private static ElfResult Fail(string error) =>
            new ElfResult { ExitCode = 125, Error = error };
    }
}