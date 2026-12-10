using System;
using System.Collections.Generic;
using Cosmos.Kernel.HAL.Devices.Storage;
using CosmosStorageManager = Cosmos.Kernel.System.Storage.StorageManager;
using HolmiumOS.Storage.Models;

namespace HolmiumOS.Storage
{
    public static class DiskManager
    {
        private static readonly List<DiskInfo> _disks = new List<DiskInfo>();

        public static IReadOnlyList<DiskInfo> Disks => _disks;

        public static bool Refresh()
        {
            _disks.Clear();

            try
            {
                IReadOnlyList<IBlockDevice> devices = CosmosStorageManager.Devices;
                for (int i = 0; i < devices.Count; i++)
                {
                    try
                    {
                        _disks.Add(new DiskInfo(devices[i], i));
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine(
                            "Block device " + i + " bilgisi okunamadi: " + ex.Message);
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Block device taramasi basarisiz: " + ex.Message);
                return false;
            }
        }

        public static bool IsWritable(DiskInfo disk)
        {
            return !disk.IsReadOnly;
        }
    }
}
