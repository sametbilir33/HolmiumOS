using System.Globalization;
using HolmiumOS.Storage;
using HolmiumOS.Storage.Models;

namespace HolmiumOS.Terminal.Commands.Storage
{
    public sealed class Df : ICommand
    {
        public string Name => "df";
        public string Description => "Disk ve bölüm kapasitelerini gösterir.";

        public int Execute(CommandContext context, string[] args)
        {
            bool human = false;

            foreach (string arg in args)
            {
                if (arg == "-h" || arg == "--human-readable")
                    human = true;
                else
                {
                    context.WriteError("Usage: df [-h]\n");
                    return 1;
                }
            }

            try
            {
                if (!StorageCommandHelper.Refresh())
                {
                    context.WriteError("df: disk bilgileri okunamadı.\n");
                    return 1;
                }

                context.Write("FILESYSTEM          SIZE                  USED                  AVAILABLE             USE%\n");

                foreach (DiskInfo disk in DiskManager.Disks)
                {
                    long size = (long)disk.SizeBytes;

                    context.Write(
                        ("/dev/" + disk.Name).PadRight(20) +
                        Format(size, human).PadRight(22) +
                        "N/A".PadRight(22) +
                        "N/A".PadRight(22) +
                        "N/A\n");

                    foreach (PartitionInfo partition in PartitionManager.GetPartitions(disk))
                    {
                        context.Write(
                            ("/dev/" + disk.Name + partition.Index).PadRight(20) +
                            Format((long)partition.SizeBytes, human).PadRight(22) +
                            "N/A".PadRight(22) +
                            "N/A".PadRight(22) +
                            "N/A\n");
                    }
                }

                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("df: " + ex.Message + "\n");
                return 1;
            }
        }

        private static string Format(long bytes, bool human)
        {
            if (!human)
                return bytes.ToString(CultureInfo.InvariantCulture) + " B";

            double value = bytes;
            string[] units = { "B", "K", "M", "G", "T" };
            int index = 0;

            while (value >= 1024 && index < units.Length - 1)
            {
                value /= 1024;
                index++;
            }

            return value.ToString("0.##", CultureInfo.InvariantCulture) + units[index];
        }
    }
}