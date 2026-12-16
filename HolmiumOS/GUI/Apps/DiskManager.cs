using System;
using System.Collections.Generic;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Storage.Models;
using HolmiumOS.Storage;
using Cosmos.Kernel.System.FileSystem;
using CosmosPartitionManager = Cosmos.Kernel.System.Storage.PartitionManager;
using CosmosStorageManager = Cosmos.Kernel.System.Storage.StorageManager;

namespace HolmiumOS.GUI.Apps
{
    public class DiskManager : AppBase
    {
        private const int TabX = 10;
        private const int TabY = 10;
        private const int TabWidth = 720;
        private const int TabHeight = 472;

        private static readonly Guid BasicDataPartitionGuid = new Guid("EBD0A0A2-B9E5-4433-87C0-68B6B72699C7");

        private TabControl? _tabs;
        private ListBox? _diskList;
        private ListBox? _partitionList;
        private ListBox? _mountList;

        // Disk detay etiketleri (ayri kontrol)
        private Label? _diskNameVal;
        private Label? _diskSizeVal;
        private Label? _diskAllocVal;
        private Label? _diskSectorVal;
        private Label? _diskFlagsVal;

        // Bolum detay etiketleri (ayri kontrol)
        private Label? _partNameVal;
        private Label? _partDiskVal;
        private Label? _partStartVal;
        private Label? _partCountVal;
        private Label? _partSizeVal;
        private Label? _partFsVal;

        // Mount detay etiketleri (ayri kontrol)
        private Label? _mountPathVal;
        private Label? _mountFsVal;
        private Label? _mountDevVal;
        private Label? _mountRoVal;

        private Label? _status;
        private ProgressBar? _capacityBar;

        private TextBox? _startSectorInput;
        private TextBox? _sectorCountInput;
        private TextBox? _volumeLabelInput;
        private TextBox? _confirmationInput;

        private ComboBox? _fileSystemCombo;

        private readonly List<DiskInfo> _disks = new List<DiskInfo>();
        private readonly List<PartitionInfo> _partitions = new List<PartitionInfo>();
        private readonly List<PartitionInfo> _visiblePartitions = new List<PartitionInfo>();
        private readonly List<MountedFileSystem> _mounts = new List<MountedFileSystem>();

        private int _selectedDisk = -1;
        private int _selectedPartition = -1;
        private int _selectedMount = -1;

        public DiskManager() : base("Disk Yonetimi")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Disk Yonetimi";
            BuildInterface();
            RefreshAll();
            Init.MarkSceneDirty();
        }

        private void BuildInterface()
        {
            _tabs = new TabControl(TabX, TabY, TabWidth, TabHeight)
            {
                TabAlignment = TabAlignment.Vertical,
                SelectedIndexChanged = index =>
                {
                    if (index == 0) RefreshDisks();
                    else if (index == 1) RefreshPartitions();
                    else RefreshMounts();

                    Init.MarkSceneDirty();
                }
            };

            BuildDisksTab(_tabs.AddTab("Diskler", showCloseButton: false));
            BuildPartitionsTab(_tabs.AddTab("Bolumler", showCloseButton: false));
            BuildMountsTab(_tabs.AddTab("Mount", showCloseButton: false));

            _tabs.SelectedIndex = 0;
            _tabs.SyncTabVisibility();

            Window!.AddControl(_tabs);
            Window.UpdateSize();
        }

        private void BuildDisksTab(TabPage page)
        {
            // Sol bolge: Disk listesi ve butonlar
            page.AddControl(new Label("Diskler", 12, 10) { Width = 210 });
            _diskList = new ListBox(12, 32, 210, 235)
            {
                OnSelectedIndexChanged = (index, _) =>
                {
                    _selectedDisk = index;
                    RefreshDiskInfo();
                    RefreshPartitions();
                    Init.MarkSceneDirty();
                }
            };
            page.AddControl(_diskList);

            page.AddControl(new Button("Yenile", 12, 278, 100, 32) { ClickAction = RefreshAll });
            page.AddControl(new Button("Bolumler", 122, 278, 100, 32)
            {
                ClickAction = () =>
                {
                    if (_tabs != null)
                    {
                        _tabs.SelectedIndex = 1;
                        _tabs.SyncTabVisibility();
                        RefreshPartitions();
                        Init.MarkSceneDirty();
                    }
                }
            });

            // Sag bolge: Her bilgi icin ayri etiket ve deger label'i
            page.AddControl(new Label("Disk Ozellikleri", 238, 10) { Width = 300 });

            page.AddControl(new Label("Ad:", 238, 36) { Width = 80 });
            _diskNameVal = new Label("-", 322, 36) { Width = 220 };
            page.AddControl(_diskNameVal);

            page.AddControl(new Label("Boyut:", 238, 60) { Width = 80 });
            _diskSizeVal = new Label("-", 322, 60) { Width = 220 };
            page.AddControl(_diskSizeVal);

            page.AddControl(new Label("Ayrilan:", 238, 84) { Width = 80 });
            _diskAllocVal = new Label("-", 322, 84) { Width = 220 };
            page.AddControl(_diskAllocVal);

            page.AddControl(new Label("Sektor:", 238, 108) { Width = 80 });
            _diskSectorVal = new Label("-", 322, 108) { Width = 220 };
            page.AddControl(_diskSectorVal);

            page.AddControl(new Label("Durum:", 238, 132) { Width = 80 });
            _diskFlagsVal = new Label("-", 322, 132) { Width = 220 };
            page.AddControl(_diskFlagsVal);

            page.AddControl(new Label("Ayrilan Kapasite", 238, 174) { Width = 300 });
            _capacityBar = new ProgressBar(238, 196, 300, 20);
            page.AddControl(_capacityBar);

            page.AddControl(new Label("Resize desteklenmiyor.", 238, 228) { Width = 300 });

            // Alt durum satiri
            page.AddControl(new Label("Durum:", 12, 376) { Width = 55 });
            _status = new Label("Hazir.", 70, 376) { Width = 470 };
            page.AddControl(_status);
        }

        private void BuildPartitionsTab(TabPage page)
        {
            // Ust sol: Bolum listesi
            page.AddControl(new Label("Bolumler", 12, 8) { Width = 210 });
            _partitionList = new ListBox(12, 28, 210, 126)
            {
                OnSelectedIndexChanged = (index, _) =>
                {
                    _selectedPartition = index;
                    RefreshPartitionInfo();
                    Init.MarkSceneDirty();
                }
            };
            page.AddControl(_partitionList);

            // Ust sag: Secili bolum detaylari (ayri labeller)
            page.AddControl(new Label("Bolum Detayi", 238, 8) { Width = 300 });

            page.AddControl(new Label("Ad:", 238, 28) { Width = 75 });
            _partNameVal = new Label("-", 315, 28) { Width = 225 };
            page.AddControl(_partNameVal);

            page.AddControl(new Label("Disk:", 238, 46) { Width = 75 });
            _partDiskVal = new Label("-", 315, 46) { Width = 225 };
            page.AddControl(_partDiskVal);

            page.AddControl(new Label("Baslangic:", 238, 64) { Width = 75 });
            _partStartVal = new Label("-", 315, 64) { Width = 100 };
            page.AddControl(_partStartVal);

            page.AddControl(new Label("Sektor:", 418, 64) { Width = 50 });
            _partCountVal = new Label("-", 468, 64) { Width = 75 };
            page.AddControl(_partCountVal);

            page.AddControl(new Label("Boyut:", 238, 82) { Width = 75 });
            _partSizeVal = new Label("-", 315, 82) { Width = 100 };
            page.AddControl(_partSizeVal);

            page.AddControl(new Label("FS:", 238, 100) { Width = 75 });
            _partFsVal = new Label("-", 315, 100) { Width = 225 };
            page.AddControl(_partFsVal);

            page.AddControl(new Button("Mount Et", 238, 124, 110, 28) { ClickAction = MountSelectedPartition });
            page.AddControl(new Button("Yenile", 358, 124, 110, 28) { ClickAction = RefreshPartitions });

            // Alt 1. sutun: Yeni bolum olusturma
            page.AddControl(new Label("Yeni Bolum", 12, 166) { Width = 165 });

            page.AddControl(new Label("Baslangic", 12, 186) { Width = 165 });
            _startSectorInput = new TextBox(12, 204, 165, 28) { MaxLength = 20, Text = "2048" };
            page.AddControl(_startSectorInput);

            page.AddControl(new Label("Sektor Sayisi", 12, 238) { Width = 165 });
            _sectorCountInput = new TextBox(12, 256, 165, 28) { MaxLength = 20 };
            page.AddControl(_sectorCountInput);

            page.AddControl(new Button("Olustur", 12, 294, 165, 32) { ClickAction = CreatePartition });

            // Alt 2. sutun: Bicimlendirme
            page.AddControl(new Label("Bicimlendir", 192, 166) { Width = 170 });

            page.AddControl(new Label("Dosya Sistemi", 192, 186) { Width = 170 });
            _fileSystemCombo = new ComboBox(192, 204, 170) { Items = new List<string> { "FAT32", "Ext2" }, SelectedIndex = 0 };
            page.AddControl(_fileSystemCombo);

            page.AddControl(new Label("Etiket", 192, 238) { Width = 170 });
            _volumeLabelInput = new TextBox(192, 256, 170, 28) { MaxLength = 11, Text = "HOLMIUM" };
            page.AddControl(_volumeLabelInput);

            page.AddControl(new Button("Bicimlendir", 192, 294, 170, 32) { ClickAction = FormatSelectedPartition });

            // Alt 3. sutun: SIL onayi ve Bolum silme
            page.AddControl(new Label("Silme Onayi", 377, 166) { Width = 165 });

            page.AddControl(new Label("Onay (SIL)", 377, 186) { Width = 165 });
            _confirmationInput = new TextBox(377, 204, 165, 28) { MaxLength = 16 };
            page.AddControl(_confirmationInput);

            page.AddControl(new Label("Yikici islem", 377, 238) { Width = 165 });
            page.AddControl(new Label("Geri alinamaz", 377, 258) { Width = 165 });

            page.AddControl(new Button("Bolumu Sil", 377, 294, 165, 32) { ClickAction = DeletePartition });

            // Alt aciklama
            page.AddControl(new Label("Bicimlendirme ve silme islemleri icin Onay kutusuna SIL yazin.", 12, 342) { Width = 530 });
        }

        private void BuildMountsTab(TabPage page)
        {
            page.AddControl(new Label("Mount Noktalari", 12, 10) { Width = 220 });
            _mountList = new ListBox(12, 32, 220, 235)
            {
                OnSelectedIndexChanged = (index, _) =>
                {
                    _selectedMount = index;
                    RefreshMountInfo();
                    Init.MarkSceneDirty();
                }
            };
            page.AddControl(_mountList);

            page.AddControl(new Button("Unmount", 12, 278, 105, 32) { ClickAction = UnmountSelected });
            page.AddControl(new Button("Yenile", 127, 278, 105, 32) { ClickAction = RefreshAll });

            page.AddControl(new Label("Mount Ozellikleri", 248, 10) { Width = 290 });

            page.AddControl(new Label("Yol:", 248, 36) { Width = 85 });
            _mountPathVal = new Label("-", 336, 36) { Width = 205 };
            page.AddControl(_mountPathVal);

            page.AddControl(new Label("FS:", 248, 60) { Width = 85 });
            _mountFsVal = new Label("-", 336, 60) { Width = 205 };
            page.AddControl(_mountFsVal);

            page.AddControl(new Label("Aygit:", 248, 84) { Width = 85 });
            _mountDevVal = new Label("-", 336, 84) { Width = 205 };
            page.AddControl(_mountDevVal);

            page.AddControl(new Label("Salt Okunur:", 248, 108) { Width = 85 });
            _mountRoVal = new Label("-", 336, 108) { Width = 205 };
            page.AddControl(_mountRoVal);

            page.AddControl(new Label("Yeni mount icin Bolumler sekmesindeki Mount Et dugmesini kullanin.", 12, 376) { Width = 530 });
        }

        private void RefreshAll()
        {
            HolmiumOS.Storage.DiskManager.Refresh();
            HolmiumOS.Storage.PartitionManager.Refresh();

            _disks.Clear();
            _partitions.Clear();
            _mounts.Clear();

            foreach (DiskInfo disk in HolmiumOS.Storage.DiskManager.Disks)
                _disks.Add(disk);

            foreach (PartitionInfo partition in HolmiumOS.Storage.PartitionManager.Partitions)
                _partitions.Add(partition);

            foreach (MountedFileSystem mount in HolmiumOS.Storage.FilesystemManager.Mounts)
                _mounts.Add(mount);

            if (_selectedDisk >= _disks.Count)
                _selectedDisk = _disks.Count - 1;

            if (_selectedPartition >= _visiblePartitions.Count)
                _selectedPartition = -1;

            if (_selectedMount >= _mounts.Count)
                _selectedMount = _mounts.Count - 1;

            RefreshDisks();
            RefreshPartitions();
            RefreshMounts();

            SetStatus("Disk: " + _disks.Count + " | Bolum: " + _partitions.Count + " | Mount: " + _mounts.Count);
            Init.MarkSceneDirty();
        }

        private void RefreshDisks()
        {
            if (_diskList == null)
                return;

            _diskList.Clear();

            foreach (DiskInfo disk in _disks)
                _diskList.AddItem(disk.Name + " (" + FormatSize(disk.SizeBytes) + ")");

            if (_disks.Count == 0)
            {
                _selectedDisk = -1;
                ClearDiskInfo("Disk bulunamadi.");
                if (_capacityBar != null) _capacityBar.Value = 0;
                return;
            }

            if (_selectedDisk < 0)
                _selectedDisk = 0;

            _diskList.SelectIndex(_selectedDisk);
            RefreshDiskInfo();
        }

        private void ClearDiskInfo(string message)
        {
            if (_diskNameVal != null) _diskNameVal.Text = message;
            if (_diskSizeVal != null) _diskSizeVal.Text = "-";
            if (_diskAllocVal != null) _diskAllocVal.Text = "-";
            if (_diskSectorVal != null) _diskSectorVal.Text = "-";
            if (_diskFlagsVal != null) _diskFlagsVal.Text = "-";
        }

        private void RefreshDiskInfo()
        {
            if (_capacityBar == null)
                return;

            if (_selectedDisk < 0 || _selectedDisk >= _disks.Count)
            {
                ClearDiskInfo("-");
                return;
            }

            DiskInfo disk = _disks[_selectedDisk];
            ulong allocated = 0;

            foreach (PartitionInfo partition in _partitions)
            {
                if (ReferenceEquals(partition.Disk.Device, disk.Device))
                    allocated += partition.SizeBytes;
            }

            int percent = disk.SizeBytes == 0 ? 0 : (int)Math.Min(100UL, allocated * 100 / disk.SizeBytes);

            if (_diskNameVal != null) _diskNameVal.Text = disk.Name;
            if (_diskSizeVal != null) _diskSizeVal.Text = FormatSize(disk.SizeBytes);
            if (_diskAllocVal != null) _diskAllocVal.Text = FormatSize(allocated) + " (%" + percent + ")";
            if (_diskSectorVal != null) _diskSectorVal.Text = disk.BlockSize + " B x " + disk.BlockCount;
            if (_diskFlagsVal != null)
            {
                string rem = disk.IsRemovable ? "Cikarilabilir" : "Sabit";
                string rw = disk.IsReadOnly ? "Salt Okunur" : "Yazilabilir";
                _diskFlagsVal.Text = rem + ", " + rw;
            }

            _capacityBar.Value = percent;
        }

        private void RefreshPartitions()
        {
            if (_partitionList == null)
                return;

            _partitionList.Clear();
            _visiblePartitions.Clear();

            foreach (PartitionInfo partition in _partitions)
            {
                if (_selectedDisk >= 0 && _selectedDisk < _disks.Count &&
                    !ReferenceEquals(partition.Disk.Device, _disks[_selectedDisk].Device))
                    continue;

                _visiblePartitions.Add(partition);
                _partitionList.AddItem(partition.Name + " (" + FormatSize(partition.SizeBytes) + ")");
            }

            if (_visiblePartitions.Count == 0)
            {
                _selectedPartition = -1;
                ClearPartitionInfo("Bolum bulunamadi.");
                return;
            }

            if (_selectedPartition < 0 || _selectedPartition >= _visiblePartitions.Count)
                _selectedPartition = 0;

            _partitionList.SelectIndex(_selectedPartition);
            RefreshPartitionInfo();
        }

        private void ClearPartitionInfo(string message)
        {
            if (_partNameVal != null) _partNameVal.Text = message;
            if (_partDiskVal != null) _partDiskVal.Text = "-";
            if (_partStartVal != null) _partStartVal.Text = "-";
            if (_partCountVal != null) _partCountVal.Text = "-";
            if (_partSizeVal != null) _partSizeVal.Text = "-";
            if (_partFsVal != null) _partFsVal.Text = "-";
        }

        private void RefreshPartitionInfo()
        {
            if (_selectedPartition < 0 || _selectedPartition >= _visiblePartitions.Count)
            {
                ClearPartitionInfo("Bolum secilmedi.");
                return;
            }

            PartitionInfo partition = _visiblePartitions[_selectedPartition];

            if (_partNameVal != null) _partNameVal.Text = partition.Name;
            if (_partDiskVal != null) _partDiskVal.Text = partition.Disk.Name;
            if (_partStartVal != null) _partStartVal.Text = partition.StartSector.ToString();
            if (_partCountVal != null) _partCountVal.Text = partition.SectorCount.ToString();
            if (_partSizeVal != null) _partSizeVal.Text = FormatSize(partition.SizeBytes);
            if (_partFsVal != null) _partFsVal.Text = GetMountedFileSystem(partition);
        }

        private string GetMountedFileSystem(PartitionInfo partition)
        {
            foreach (MountedFileSystem mount in _mounts)
                if (mount.Partition != null && ReferenceEquals(mount.Partition.Partition, partition.Partition))
                    return mount.FileSystem.ToString() + " (" + mount.MountPoint + ")";

            return "Mount edilmemis";
        }

        private void RefreshMounts()
        {
            if (_mountList == null)
                return;

            _mountList.Clear();

            foreach (MountedFileSystem mount in _mounts)
                _mountList.AddItem(mount.MountPoint + " (" + mount.FileSystem + (mount.IsReadOnly ? ", RO" : "") + ")");

            if (_mounts.Count == 0)
            {
                _selectedMount = -1;
                ClearMountInfo("Aktif mount yok.");
                return;
            }

            if (_selectedMount < 0 || _selectedMount >= _mounts.Count)
                _selectedMount = 0;

            _mountList.SelectIndex(_selectedMount);
            RefreshMountInfo();
        }

        private void ClearMountInfo(string message)
        {
            if (_mountPathVal != null) _mountPathVal.Text = message;
            if (_mountFsVal != null) _mountFsVal.Text = "-";
            if (_mountDevVal != null) _mountDevVal.Text = "-";
            if (_mountRoVal != null) _mountRoVal.Text = "-";
        }

        private void RefreshMountInfo()
        {
            if (_selectedMount < 0 || _selectedMount >= _mounts.Count)
            {
                ClearMountInfo("-");
                return;
            }

            MountedFileSystem mount = _mounts[_selectedMount];

            if (_mountPathVal != null) _mountPathVal.Text = mount.MountPoint;
            if (_mountFsVal != null) _mountFsVal.Text = mount.FileSystem.ToString();
            if (_mountDevVal != null) _mountDevVal.Text = mount.Device.Name;
            if (_mountRoVal != null) _mountRoVal.Text = mount.IsReadOnly ? "Evet" : "Hayir";
        }

        private void CreatePartition()
        {
            if (_selectedDisk < 0 || _selectedDisk >= _disks.Count)
            {
                SetStatus("Once bir disk secin.");
                return;
            }

            if (_startSectorInput == null || _sectorCountInput == null ||
                !ulong.TryParse(_startSectorInput.Text, out ulong startSector) ||
                !ulong.TryParse(_sectorCountInput.Text, out ulong sectorCount))
            {
                SetStatus("Gecerli sektor degerleri girin.");
                return;
            }

            DiskInfo disk = _disks[_selectedDisk];

            if (disk.IsReadOnly || sectorCount == 0 || startSector < 2048 ||
                startSector >= disk.BlockCount ||
                sectorCount > disk.BlockCount - startSector)
            {
                SetStatus("Disk veya sektor araligi uygun degil.");
                return;
            }

            foreach (MountedFileSystem mount in _mounts)
            {
                if (ReferenceEquals(mount.Device, disk.Device) && mount.Partition == null)
                {
                    SetStatus("Diskin tamami mount edilmis. Once guvenli sekilde unmount edin.");
                    return;
                }
            }

            try
            {
                if (!CosmosPartitionManager.Create(disk.Device, startSector, sectorCount, 0x0C, BasicDataPartitionGuid))
                {
                    SetStatus("Bolum olusturulamadi. Diskte GPT/MBR tablosu bulunmali ve aralik bos olmalidir.");
                    return;
                }

                CosmosStorageManager.RescanPartitions(disk.Device);
                RefreshAll();
                SetStatus("Bolum olusturuldu.");
            }
            catch (Exception ex)
            {
                SetStatus("Bolum olusturma hatasi: " + ex.Message);
            }
        }

        private void DeletePartition()
        {
            if (_selectedPartition < 0 || _selectedPartition >= _visiblePartitions.Count)
            {
                SetStatus("Silinecek bolumu secin.");
                return;
            }

            if (_confirmationInput == null || _confirmationInput.Text != "SIL")
            {
                SetStatus("Onay icin kutuya SIL yazin.");
                return;
            }

            PartitionInfo partition = _visiblePartitions[_selectedPartition];

            if (partition.IsWholeDevice || partition.Disk.IsReadOnly)
            {
                SetStatus("Bu aygit silinemez.");
                return;
            }

            foreach (MountedFileSystem mount in _mounts)
            {
                if (mount.Partition != null &&
                    ReferenceEquals(mount.Partition.Partition, partition.Partition))
                {
                    SetStatus("Mount edilmis bolum silinemez: " + mount.MountPoint);
                    return;
                }
            }

            if (StorageManager.BootMedia?.Partition != null &&
                ReferenceEquals(StorageManager.BootMedia.Partition.Partition, partition.Partition))
            {
                SetStatus("Boot medyasi bolumu korunuyor.");
                return;
            }

            try
            {
                var location = new CosmosPartitionManager.PartitionLocation(partition.StartSector, partition.SectorCount);

                if (!CosmosPartitionManager.Delete(partition.Disk.Device, location))
                {
                    SetStatus("Bolum silinemedi.");
                    return;
                }

                CosmosStorageManager.RescanPartitions(partition.Disk.Device);
                _confirmationInput.Text = "";
                RefreshAll();
                SetStatus("Bolum tablosu guncellendi. Bolum silindi.");
            }
            catch (Exception ex)
            {
                SetStatus("Silme hatasi: " + ex.Message);
            }
        }

        private void FormatSelectedPartition()
        {
            if (_selectedPartition < 0 || _selectedPartition >= _visiblePartitions.Count)
            {
                SetStatus("Once bir bolum secin.");
                return;
            }

            if (_confirmationInput == null || _confirmationInput.Text != "SIL")
            {
                SetStatus("Bicimlendirme onayi icin SIL yazin.");
                return;
            }

            PartitionInfo partition = _visiblePartitions[_selectedPartition];

            if (IsProtectedPartition(partition) || IsMounted(partition))
            {
                SetStatus("Bu bolum korunuyor veya halen mount edilmis.");
                return;
            }

            string label = _volumeLabelInput?.Text ?? "HOLMIUM";
            if (string.IsNullOrWhiteSpace(label))
                label = "HOLMIUM";

            bool success;
            string error;

            if (_fileSystemCombo?.SelectedIndex == 1)
                success = FilesystemManager.FormatExt2(partition, label, out error);
            else
                success = FilesystemManager.FormatFat32(partition, label, out error);

            _confirmationInput.Text = "";
            SetStatus(success ? "Bicimlendirme tamamlandi." : error);
            RefreshAll();
        }

        private bool IsMounted(PartitionInfo partition)
        {
            foreach (MountedFileSystem mount in _mounts)
                if (mount.Partition != null && ReferenceEquals(mount.Partition.Partition, partition.Partition))
                    return true;

            return false;
        }

        private bool IsProtectedPartition(PartitionInfo partition)
        {
            if (partition.IsWholeDevice)
                return true;

            if (StorageManager.BootMedia?.Partition != null &&
                ReferenceEquals(StorageManager.BootMedia.Partition.Partition, partition.Partition))
                return true;

            foreach (MountedFileSystem mount in _mounts)
                if (mount.MountPoint == "/mnt" && mount.Partition != null &&
                    ReferenceEquals(mount.Partition.Partition, partition.Partition))
                    return true;

            return false;
        }

        private void MountSelectedPartition()
        {
            if (_selectedPartition < 0 || _selectedPartition >= _visiblePartitions.Count)
            {
                SetStatus("Once bir bolum secin.");
                return;
            }

            PartitionInfo partition = _visiblePartitions[_selectedPartition];
            string mountPoint = "/mnt/media/diskmanager" + partition.Disk.Index + "_" + partition.Index;

            if (IsMounted(partition))
            {
                SetStatus("Bu bolum zaten mount edilmis.");
                return;
            }

            if (FilesystemManager.TryDetectAndMount(partition, mountPoint, out _, out string error))
            {
                RefreshAll();
                SetStatus("Mount edildi: " + mountPoint);
            }
            else
            {
                SetStatus("Mount basarisiz: " + error);
            }
        }

        private void UnmountSelected()
        {
            if (_selectedMount < 0 || _selectedMount >= _mounts.Count)
            {
                SetStatus("Unmount edilecek mount noktasini secin.");
                return;
            }

            MountedFileSystem mount = _mounts[_selectedMount];

            if (mount.MountPoint == "/mnt" || mount.MountPoint == "/bootmedia")
            {
                SetStatus("Sistem veya boot mount noktasi kaldirilamaz.");
                return;
            }

            if (FilesystemManager.Unmount(mount.MountPoint, out string error))
            {
                RefreshAll();
                SetStatus("Unmount tamamlandi.");
            }
            else
            {
                SetStatus(error);
            }
        }

        private void SetStatus(string message)
        {
            if (_status != null)
                _status.Text = message;

            SendNotification("Disk Yonetimi", message);
            Init.MarkSceneDirty();
        }

        private static string FormatSize(ulong bytes)
        {
            const ulong KB = 1024;
            const ulong MB = KB * 1024;
            const ulong GB = MB * 1024;
            const ulong TB = GB * 1024;

            if (bytes >= TB) return (bytes / TB) + "." + (bytes % TB * 10 / TB) + " TB";
            if (bytes >= GB) return (bytes / GB) + "." + (bytes % GB * 10 / GB) + " GB";
            if (bytes >= MB) return (bytes / MB) + "." + (bytes % MB * 10 / MB) + " MB";
            if (bytes >= KB) return (bytes / KB) + " KB";
            return bytes + " B";
        }
    }
}