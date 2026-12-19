using System.Globalization;

namespace HolmiumOS.Terminal.Commands.System
{
    public sealed class Free : ICommand
    {
        public string Name => "free";
        public string Description => "Bellek kullanımını Linux benzeri biçimde gösterir.";

        private enum UnitMode { Human, Bytes, KiB, MiB, GiB, SI }

        private static string Format(long bytes, UnitMode mode)
        {
            if (bytes < 0) bytes = 0;
            if (mode == UnitMode.Bytes) return bytes.ToString(CultureInfo.InvariantCulture);
            if (mode == UnitMode.KiB) return (bytes / 1024.0).ToString("0.##", CultureInfo.InvariantCulture);
            if (mode == UnitMode.MiB) return (bytes / 1048576.0).ToString("0.##", CultureInfo.InvariantCulture);
            if (mode == UnitMode.GiB) return (bytes / 1073741824.0).ToString("0.##", CultureInfo.InvariantCulture);

            double divisor = mode == UnitMode.SI ? 1000 : 1024;
            string[] units = mode == UnitMode.SI ? new[] { "B", "kB", "MB", "GB", "TB" } : new[] { "B", "KiB", "MiB", "GiB", "TiB" };
            double value = bytes;
            int index = 0;
            while (value >= divisor && index < units.Length - 1) { value /= divisor; index++; }
            return value.ToString("0.##", CultureInfo.InvariantCulture) + " " + units[index];
        }

        private static string Cell(long bytes, UnitMode mode) => Format(bytes, mode).PadLeft(12);

        public int Execute(CommandContext context, string[] args)
        {
            UnitMode mode = UnitMode.Human;
            bool showTotal = false;

            foreach (string arg in args)
            {
                switch (arg)
                {
                    case "-b":
                    case "--bytes": mode = UnitMode.Bytes; break;
                    case "-k":
                    case "--kibi": mode = UnitMode.KiB; break;
                    case "-m":
                    case "--mebi": mode = UnitMode.MiB; break;
                    case "-g":
                    case "--gibi": mode = UnitMode.GiB; break;
                    case "-h":
                    case "--human": mode = UnitMode.Human; break;
                    case "--si": mode = UnitMode.SI; break;
                    case "-t":
                    case "--total": showTotal = true; break;
                    case "--help":
                        context.Write("Usage: free [OPTION]\n");
                        context.Write("  -b, --bytes   Show bytes\n  -k, --kibi    Show KiB\n  -m, --mebi    Show MiB\n  -g, --gibi    Show GiB\n  -h, --human   Human-readable output\n      --si      Use decimal units\n  -t, --total   Show total row\n");
                        return 0;
                    default:
                        context.WriteError("free: unknown option: " + arg + "\n");
                        return 2;
                }
            }

            try
            {
                global::System.GCMemoryInfo info = global::System.GC.GetGCMemoryInfo();
                long ramTotal = info.TotalAvailableMemoryBytes;
                long ramUsed = info.MemoryLoadBytes;
                long ramFree = global::System.Math.Max(0, ramTotal - ramUsed);
                long heapUsed = global::System.GC.GetTotalMemory(false);
                long heapCommitted = info.TotalCommittedBytes;
                long heapFree = global::System.Math.Max(0, heapCommitted - heapUsed);

                context.Write("               total        used        free\n");
                context.Write("Mem:       " + Cell(ramTotal, mode) + Cell(ramUsed, mode) + Cell(ramFree, mode) + "\n");
                context.Write("Heap:      " + Cell(heapCommitted, mode) + Cell(heapUsed, mode) + Cell(heapFree, mode) + "\n");

                if (showTotal)
                {
                    context.Write("Total:     " + Cell(ramTotal + heapCommitted, mode) + Cell(ramUsed + heapUsed, mode) + Cell(ramFree + heapFree, mode) + "\n");
                }

                context.Write("\nMemory details:\n");
                context.Write("  RAM capacity:       " + Format(ramTotal, mode) + "\n");
                context.Write("  RAM load snapshot:  " + Format(ramUsed, mode) + "\n");
                context.Write("  GC heap size:       " + Format(info.HeapSizeBytes, mode) + "\n");
                context.Write("  GC committed:       " + Format(heapCommitted, mode) + "\n");
                context.Write("  GC fragmented:      " + Format(info.FragmentedBytes, mode) + "\n");
                context.Write("  GC collections:     " + global::System.GC.CollectionCount(0) + "\n");
                context.Write("  Shared memory:      Not supported\n");
                context.Write("  Buffers/cache:      Not supported\n");
                context.Write("  Swap:               Not supported\n");
                context.Write("\nNote: RAM load is the last GC memory snapshot.\n");
                return 0;
            }
            catch (global::System.Exception ex)
            {
                context.WriteError("free: " + ex.Message + "\n");
                return 1;
            }
        }
    }
}