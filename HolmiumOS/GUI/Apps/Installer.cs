using System;
using System.Collections.Generic;
using System.IO;
using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Input.Layouts;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Storage;
using HolmiumOS.Storage.Models;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
    public class Installer : AppBase
    {
        private const string InstallMountPoint = "/install";

        private static readonly string[] LayoutIds = { "tr", "us", "gb", "de", "fr", "es", "dvorak" };
        private static readonly string[] LayoutNames =
        {
            "Turkce Q", "US QWERTY", "UK QWERTY", "Almanca QWERTZ",
            "Fransizca AZERTY", "Ispanyolca QWERTY", "US Dvorak"
        };
        private static readonly string[] PartitionTableNames =
        {
            "GPT (Onerilen)", "MBR (Uyumluluk)"
        };
        private static readonly string[] RequiredInstallFiles =
        {
            "boot/HolmiumOS.elf",
            "boot/limine/limine.conf",
            "EFI/BOOT/BOOTX64.EFI",
            "Resources/Cosmos.png",
            "Resources/Cursor.png",
            "Resources/CursorMove.png",
            "Resources/CursorResizeE.png",
            "Resources/CursorResizeN.png",
            "Resources/CursorResizeNE.png",
            "Resources/CursorResizeNW.png",
            "Resources/CursorResizeS.png",
            "Resources/CursorResizeSE.png",
            "Resources/CursorResizeSW.png",
            "Resources/CursorResizeW.png",
            "Resources/Fonts/IBMPlexMono-Regular.ttf",
            "Resources/Fonts/IBMPlexSans-Regular.ttf",
            "Resources/Fonts/OFL.txt",
            "Resources/Icons/icon-atlas.png",
            "Resources/Icons/LICENSE",
            "Resources/Icons/NOTICE",
            "Resources/Wallpaper.png",
            "Resources/WallpaperCosmos.png",
            "Resources/WallpaperHolmium.png",
            "Resources/WallpaperSunset.png"
        };

        private readonly List<DiskInfo> _disks = new List<DiskInfo>();
        private ComboBox? _diskSelector;
        private ComboBox? _partitionTableSelector;
        private ComboBox? _layoutSelector;
        private TextBox? _userNameInput;
        private TextBox? _rootPasswordInput;
        private TextBox? _rootPasswordConfirmation;
        private TextBox? _userPasswordInput;
        private TextBox? _userPasswordConfirmation;
        private TextBox? _diskNameConfirmation;
        private DiskInfo? _selectedDisk;
        private string _userName = string.Empty;
        private string _rootPassword = string.Empty;
        private string _userPassword = string.Empty;
        private string _keyboardLayout = "tr";
        private PartitionTableKind _partitionTable = PartitionTableKind.Gpt;
        private bool _installationStarted;
        private bool _targetMounted;
        private string? _notice;

        public Installer() : base("Kurulum")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "HolmiumOS Kurulumu";
            Window.MinimumWidth = 560;

            if (!Init.IsLiveMode)
            {
                ShowResult(false, "Kurulum uygulamasi yalnizca Live Mode'da acilabilir.");
                return;
            }

            if (!HasInstallSource())
            {
                ShowResult(
                    false,
                    "Kurulum ISO'sundaki boot veya Resources dosyalari bulunamadi.");
                return;
            }

            RefreshDisks();
            ShowDiskStep();
        }

        private static bool HasInstallSource()
        {
            return HasRequiredInstallFiles("/bootmedia");
        }

        private static bool HasRequiredInstallFiles(
            string root,
            string resourcesDirectory = "Resources")
        {
            foreach (string relativePath in RequiredInstallFiles)
            {
                string path = relativePath.StartsWith(
                        "Resources/",
                        StringComparison.Ordinal)
                    ? root + "/" + resourcesDirectory +
                      relativePath.Substring("Resources".Length)
                    : root + "/" + relativePath;

                if (!File.Exists(path))
                    return false;
            }

            return true;
        }

        private void RefreshDisks()
        {
            _disks.Clear();
            DiskInfo? bootDisk = StorageManager.BootMedia?.Disk;
            foreach (DiskInfo device in DiskManager.Disks)
            {
                if (!DiskManager.IsWritable(device) ||
                    (bootDisk != null &&
                     ReferenceEquals(bootDisk.Device, device.Device)))
                    continue;

                _disks.Add(device);
            }
        }

        private void ResetControls(int minimumHeight)
        {
            if (Window == null)
                return;

            Window.Controls.Clear();
            Window.MinimumHeight = minimumHeight;
        }

        private void AddLabel(string text, int x, int y, int width = 500)
        {
            if (Window == null)
                return;

            var label = new Label(text, x, y) { Width = width };
            Window.AddControl(label);
        }

        private void AddButton(string text, int x, int y, Action onClick)
        {
            if (Window == null)
                return;

            var button = new Button(text, x, y, 150, 38)
            {
                ClickAction = onClick
            };
            Window.AddControl(button);
        }

        private void ShowDiskStep()
        {
            if (Window == null)
                return;

            ResetControls(340);
            Window.Title = "Kurulum - Hedef Disk";
            AddLabel("HolmiumOS'u kuracaginiz diski secin.", 20, 18);
            AddLabel("Secilen diskin tamamindaki veriler silinecek.", 20, 48);
            AddLabel("Kurulum UEFI ve FAT32 kullanir; GPT onerilir.", 20, 72);

            _diskSelector = new ComboBox(20, 108, 500);
            for (int i = 0; i < _disks.Count; i++)
                _diskSelector.Items.Add(DescribeDisk(_disks[i]));
            if (_disks.Count > 0)
                _diskSelector.SelectedIndex = 0;
            Window.AddControl(_diskSelector);

            AddLabel("Bolum tablosu", 20, 154);
            _partitionTableSelector = new ComboBox(20, 176, 500);
            for (int i = 0; i < PartitionTableNames.Length; i++)
                _partitionTableSelector.Items.Add(PartitionTableNames[i]);
            _partitionTableSelector.SelectedIndex =
                _partitionTable == PartitionTableKind.Gpt ? 0 : 1;
            _partitionTableSelector.OnSelectedIndexChanged =
                ApplySelectedPartitionTable;
            Window.AddControl(_partitionTableSelector);

            if (_disks.Count == 0)
                AddLabel("Yazilabilir disk bulunamadi.", 20, 218);

            if (!string.IsNullOrEmpty(_notice))
                AddLabel(_notice, 20, 240);

            AddButton("Iptal", 20, 282, () => AppManager.Close(this));
            AddButton("Ileri", 370, 282, SelectDisk);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void ApplySelectedPartitionTable(string selectedName)
        {
            _partitionTable = selectedName == PartitionTableNames[1]
                ? PartitionTableKind.Mbr
                : PartitionTableKind.Gpt;
        }

        private static string DescribeDisk(DiskInfo disk)
        {
            ulong sizeMiB = disk.SizeBytes / (1024UL * 1024UL);
            return disk.Name + " - " + sizeMiB + " MiB";
        }

        private void SelectDisk()
        {
            if (_diskSelector == null ||
                _diskSelector.SelectedIndex < 0 ||
                _diskSelector.SelectedIndex >= _disks.Count)
            {
                _notice = "Once kurulacak diski secin.";
                ShowDiskStep();
                return;
            }

            _selectedDisk = _disks[_diskSelector.SelectedIndex];
            _notice = null;
            ShowKeyboardStep();
        }

        private void ShowKeyboardStep()
        {
            if (Window == null)
                return;

            ResetControls(300);
            Window.Title = "Kurulum - Klavye Duzeni";
            AddLabel("Kurulumdan sonra kullanilacak klavye duzenini secin.", 20, 18);

            _layoutSelector = new ComboBox(20, 84, 360);
            for (int i = 0; i < LayoutNames.Length; i++)
                _layoutSelector.Items.Add(LayoutNames[i]);
            for (int i = 0; i < LayoutIds.Length; i++)
                if (LayoutIds[i] == _keyboardLayout)
                    _layoutSelector.SelectedIndex = i;
            _layoutSelector.OnSelectedIndexChanged = ApplySelectedLayout;
            Window.AddControl(_layoutSelector);

            if (!string.IsNullOrEmpty(_notice))
                AddLabel(_notice, 20, 142);

            AddButton("Geri", 20, 204, ShowDiskStep);
            AddButton("Ileri", 370, 204, ShowAccountStep);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void ShowAccountStep()
        {
            if (Window == null)
                return;

            ResetControls(420);
            Window.Title = "Kurulum - Kullanici";
            AddLabel("Root ve normal kullanici hesaplarini olusturun.", 20, 16);

            AddLabel("Kullanici adi", 20, 48);
            _userNameInput = new TextBox(20, 68, 490, 34) { MaxLength = 32, Text = _userName };
            Window.AddControl(_userNameInput);

            AddLabel("Root parolasi", 20, 108);
            _rootPasswordInput = new TextBox(20, 128, 490, 34) { MaxLength = 64, PasswordMode = true, Text = _rootPassword };
            Window.AddControl(_rootPasswordInput);

            AddLabel("Root parolasini tekrar girin", 20, 168);
            _rootPasswordConfirmation = new TextBox(20, 188, 490, 34) { MaxLength = 64, PasswordMode = true };
            Window.AddControl(_rootPasswordConfirmation);

            AddLabel("Kullanici parolasi", 20, 228);
            _userPasswordInput = new TextBox(20, 248, 490, 34) { MaxLength = 64, PasswordMode = true, Text = _userPassword };
            Window.AddControl(_userPasswordInput);

            AddLabel("Kullanici parolasini tekrar girin", 20, 288);
            _userPasswordConfirmation = new TextBox(20, 308, 490, 34) { MaxLength = 64, PasswordMode = true };
            Window.AddControl(_userPasswordConfirmation);

            if (!string.IsNullOrEmpty(_notice))
                AddLabel(_notice, 20, 350);

            AddButton("Geri", 20, 380, ShowKeyboardStep);
            AddButton("Ileri", 370, 380, ValidateAccount);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void ApplySelectedLayout(string selectedName)
        {
            for (int i = 0; i < LayoutNames.Length; i++)
            {
                if (LayoutNames[i] != selectedName)
                    continue;

                _keyboardLayout = LayoutIds[i];
                SetKeyboardLayout(_keyboardLayout);
                Init.MarkSceneDirty();
                return;
            }
        }

        private static void SetKeyboardLayout(string layout)
        {
            switch (layout)
            {
                case "us": KeyboardManager.SetLayout(new USStandardLayout()); break;
                case "gb": KeyboardManager.SetLayout(new GBStandardLayout()); break;
                case "de": KeyboardManager.SetLayout(new DEStandardLayout()); break;
                case "fr": KeyboardManager.SetLayout(new FRStandardLayout()); break;
                case "es": KeyboardManager.SetLayout(new ESStandardLayout()); break;
                case "dvorak": KeyboardManager.SetLayout(new USDvorakLayout()); break;
                default: KeyboardManager.SetLayout(new TRStandardLayout()); break;
            }
        }

        private void ValidateAccount()
        {
            _userName = _userNameInput?.Text.Trim().ToLowerInvariant() ?? string.Empty;
            _rootPassword = _rootPasswordInput?.Text ?? string.Empty;
            _userPassword = _userPasswordInput?.Text ?? string.Empty;

            if (!UserManager.IsValidUsername(_userName, out string usernameError) || _userName == "root")
            {
                _notice = _userName == "root" ? "Normal kullanici adi root olamaz." : usernameError;
                ShowAccountStep();
                return;
            }

            if (string.IsNullOrEmpty(_rootPassword) ||
                _rootPassword != (_rootPasswordConfirmation?.Text ?? string.Empty))
            {
                _notice = "Root parolasi bos olamaz ve iki giris ayni olmalidir.";
                ShowAccountStep();
                return;
            }

            if (string.IsNullOrEmpty(_userPassword) ||
                _userPassword != (_userPasswordConfirmation?.Text ?? string.Empty))
            {
                _notice = "Kullanici parolasi bos olamaz ve iki giris ayni olmalidir.";
                ShowAccountStep();
                return;
            }

            _notice = null;
            ShowConfirmationStep();
        }

        private void ShowConfirmationStep()
        {
            if (Window == null || _selectedDisk == null)
                return;

            ResetControls(380);
            Window.Title = "Kurulum - Son Onay";
            AddLabel("Kurulum ozeti", 20, 18);
            AddLabel("Disk: " + DescribeDisk(_selectedDisk), 20, 54);
            AddLabel("Bolum tablosu: " + GetPartitionTableName(_partitionTable), 20, 82);
            AddLabel("Bolum: EFI System Partition, FAT32", 20, 110);
            AddLabel("Hesaplar: root ve " + _userName, 20, 138);
            AddLabel("Klavye: " + GetLayoutName(_keyboardLayout), 20, 166);
            AddLabel("UYARI: Disk bolum tablosu yeniden yazilacak.", 20, 198);
            AddLabel("Onaylamak icin disk adini aynen yazin:", 20, 226);

            _diskNameConfirmation = new TextBox(20, 250, 490, 36) { MaxLength = 64 };
            Window.AddControl(_diskNameConfirmation);

            if (!string.IsNullOrEmpty(_notice))
                AddLabel(_notice, 20, 294);

            AddButton("Geri", 20, 330, ShowAccountStep);
            AddButton("Diski sil ve kur", 350, 330, StartInstallation);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private static string GetLayoutName(string layout)
        {
            for (int i = 0; i < LayoutIds.Length; i++)
                if (LayoutIds[i] == layout)
                    return LayoutNames[i];
            return LayoutNames[0];
        }

        private static string GetPartitionTableName(PartitionTableKind tableKind)
        {
            return tableKind == PartitionTableKind.Gpt
                ? PartitionTableNames[0]
                : PartitionTableNames[1];
        }

        private void StartInstallation()
        {
            if (_selectedDisk == null)
            {
                _notice = "Kurulum diski secilmedi.";
                ShowConfirmationStep();
                return;
            }

            if (_diskNameConfirmation?.Text != _selectedDisk.Name)
            {
                _notice = "Devam etmek icin secilen diskin adini aynen yazin.";
                ShowConfirmationStep();
                return;
            }

            if (_installationStarted)
                return;

            _installationStarted = true;
            PerformInstallation();
        }

        private void PerformInstallation()
        {
            if (_selectedDisk == null)
                return;

            string previousStorageRoot = UserManager.StorageRoot;
            try
            {
                if (!HasInstallSource())
                    throw new InvalidOperationException(
                        "Kurulum medyasinda gerekli boot veya Resources dosyalari eksik.");

                if (!FilesystemManager.UnmountDisk(_selectedDisk, out string unmountError))
                    throw new InvalidOperationException(
                        "Secilen diskteki bolumler kaldirilamadi: " + unmountError);

                if (!PartitionManager.CreateInstallerPartition(
                        _selectedDisk,
                        _partitionTable,
                        out PartitionInfo? targetPartition,
                        out string partitionError) ||
                    targetPartition == null)
                {
                    throw new InvalidOperationException(partitionError);
                }

                if (!FilesystemManager.FormatFat32(
                        targetPartition,
                        "HOLMIUMOS",
                        out string formatError))
                {
                    throw new InvalidOperationException(formatError);
                }

                if (!FilesystemManager.TryMountPartition(
                        targetPartition,
                        InstallMountPoint,
                        FileSystemKind.Fat,
                        out _,
                        out string mountError))
                {
                    throw new InvalidOperationException(mountError);
                }

                _targetMounted = true;
                CreateSystemDirectories();
                CopyDirectory("/bootmedia/boot", InstallMountPoint + "/boot");
                CopyDirectory("/bootmedia/EFI", InstallMountPoint + "/EFI");
                CopyDirectory("/bootmedia/Resources", InstallMountPoint + "/boot/Resources");

                if (!HasRequiredInstallFiles(InstallMountPoint, "boot/Resources"))
                    throw new InvalidOperationException(
                        "Boot veya Resources dosyalari kurulum diskine eksik kopyalandi.");

                File.WriteAllText(InstallMountPoint + "/etc/keyboard-layout", _keyboardLayout);

                UserManager.StorageRoot = InstallMountPoint;
                if (!UserManager.CreateRoot(_rootPassword))
                    throw new InvalidOperationException("Root hesabi olusturulamadi.");
                if (!UserManager.CreateUser(_userName, _userPassword))
                    throw new InvalidOperationException("Normal kullanici olusturulamadi.");

                File.WriteAllText(InstallMountPoint + "/etc/holmiumos-installed", "HolmiumOS");

                if (!FilesystemManager.Unmount(InstallMountPoint, out string unmountTargetError))
                    throw new InvalidOperationException(
                        "Kurulum bolumu kapatilamadi: " + unmountTargetError);
                _targetMounted = false;

                ShowResult(true, "Kurulum tamamlandi. ISO'yu cikarip UEFI boot menusunden diski secin.");
            }
            catch (Exception ex)
            {
                string message = "Kurulum basarisiz: " + ex.GetType().Name + " - " + ex.Message;
                if (_targetMounted)
                {
                    try
                    {
                        if (FilesystemManager.Unmount(InstallMountPoint, out string cleanupError))
                            _targetMounted = false;
                        else
                            message += " Kurulum bolumu mount halinde kaldi: " + cleanupError;
                    }
                    catch (Exception cleanupException)
                    {
                        message += " Bolum kaldirilamadi: " + cleanupException.Message;
                    }
                }

                ShowResult(false, message);
            }
            finally
            {
                UserManager.StorageRoot = previousStorageRoot;
            }
        }

        private static void CreateSystemDirectories()
        {
            Directory.CreateDirectory(InstallMountPoint + "/bin");
            Directory.CreateDirectory(InstallMountPoint + "/dev");
            Directory.CreateDirectory(InstallMountPoint + "/etc");
            Directory.CreateDirectory(InstallMountPoint + "/home");
            Directory.CreateDirectory(InstallMountPoint + "/root");
            Directory.CreateDirectory(InstallMountPoint + "/system");
            Directory.CreateDirectory(InstallMountPoint + "/tmp");
            Directory.CreateDirectory(InstallMountPoint + "/boot");
            Directory.CreateDirectory(InstallMountPoint + "/EFI");
        }

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);

            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);

            foreach (string directory in Directory.GetDirectories(source))
                CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }

        private void ShowResult(bool success, string message)
        {
            if (Window == null)
                return;

            _notice = null;
            ResetControls(260);
            Window.Title = success ? "Kurulum tamamlandi" : "Kurulum hatasi";
            AddLabel(success ? "HolmiumOS diske kuruldu." : "Kurulum tamamlanamadi.", 20, 20);
            AddLabel(message, 20, 56);
            if (success)
            {
                AddLabel("Otomatik acilmazsa UEFI Boot from EFI File secenegini kullanin.", 20, 88);
                AddLabel("Dosya: EFI/BOOT/BOOTX64.EFI", 20, 114);
            }
            AddButton("Kapat", 370, 140, () => AppManager.Close(this));
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }
    }
}
