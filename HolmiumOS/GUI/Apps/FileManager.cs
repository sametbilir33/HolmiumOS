using Cosmos.Kernel.System.Input;
using HolmiumOS.Storage;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
    public class FileManager : AppBase
    {
        private Button? btnBack;
        private TextBox? txtPath;
        private Button? btnGo;
        private Button? btnOpen;
        private Button? btnRefresh;
        private Label? lblStatus;
        private Label? lblPlacesTitle;
        private Label? lblFilesTitle;
        private ListBox? lstPlaces;
        private ListView? lstFiles;

        private string currentPath = "/";
        private int selectedIndex = -1;
        private long lastClickTicks = 0;
        private const long DoubleClickMaxTicks = TimeSpan.TicksPerMillisecond * 650;
        private string? initialPathOverride;
        private string? copiedItemPath;
        private bool copiedItemIsDirectory;
        private readonly Action<string>? fileSelected;

        private readonly List<ItemEntry> currentItems = new List<ItemEntry>();
        private readonly List<ItemEntry> visibleItems = new List<ItemEntry>();
        private readonly List<string> placePaths = new List<string>();

        private const int BarY = 8;
        private const int BarHeight = 34;

        private const int PlacesX = 10;
        private const int PlacesY = 50;
        private const int PlacesWidth = 175;
        private const int PlacesHeight = 352;

        private const int FilesX = 195;
        private const int FilesY = 50;
        private const int FilesWidth = 495;
        private const int FilesHeight = 352;

        private Action? fsChangedHandler;

        public FileManager() : base("Dosyalar")
        {
        }

        public FileManager(string? initialPath = null) : base("Dosyalar")
        {
            initialPathOverride = initialPath;
        }

        public FileManager(string? initialPath, Action<string> onFileSelected) : base("Dosya Sec")
        {
            initialPathOverride = initialPath;
            fileSelected = onFileSelected ?? throw new ArgumentNullException(nameof(onFileSelected));
        }

        public override void Load()
        {
            try
            {
                if (Window == null)
                    return;

                Window.Title = fileSelected == null ? "Dosyalar" : "Dosya Sec";
                InitUserPath();

                // Üst MenuBar
                var menuBar = new MenuBar(0, 0, 700, 26);

                var dosyaMenu = new MenuItem("Dosya");
                if (fileSelected == null)
                {
                    dosyaMenu.Add(new MenuItem("Yeni Klasor", CreateNewFolder));
                    dosyaMenu.Add(new MenuItem("Yeni Dosya", CreateNewFile));
                    dosyaMenu.Add(new MenuItem("Ac", OpenSelectedItem));
                    dosyaMenu.Add(new MenuItem("Kopyala", CopySelectedItem, "Ctrl+C"));
                    dosyaMenu.Add(new MenuItem("Yapistir", PasteCopiedItem, "Ctrl+V"));
                    dosyaMenu.Add(new MenuItem("Yeniden Adlandir", RenameSelectedItem, "F2"));
                    dosyaMenu.Add(new MenuItem("Sil", DeleteSelectedItem, "Delete"));
                    dosyaMenu.Add(MenuItem.Separator());
                }
                dosyaMenu.Add(new MenuItem("Kapat", () => AppManager.Close(this)));

                var gorunumMenu = new MenuItem("Gorunum");
                gorunumMenu.Add(new MenuItem("Yenile", () => LoadDirectory(currentPath), "F5"));
                gorunumMenu.Add(new MenuItem("Kok Dizin (/)", () =>
                {
                    LoadDirectory("/");
                }));
                gorunumMenu.Add(new MenuItem("Ev Klasoru", NavigateToHome));

                var gezintiMenu = new MenuItem("Gezinti");
                gezintiMenu.Add(new MenuItem("Geri", DoNavigateBack));
                gezintiMenu.Add(new MenuItem("Yola Git...", PromptNavigatePath));

                menuBar.AddMenu(dosyaMenu);
                menuBar.AddMenu(gorunumMenu);
                menuBar.AddMenu(gezintiMenu);
                Window.SetMenuBar(menuBar);

                // Sade Araç Çubuğu
                btnBack = new Button("<", 10, BarY, 34, BarHeight)
                {
                    ClickAction = DoNavigateBack
                };

                txtPath = new TextBox(48, BarY, 446, BarHeight)
                {
                    Text = currentPath,
                    MaxLength = 120
                };

                btnGo = new Button("Git", 498, BarY, 54, BarHeight)
                {
                    ClickAction = NavigateToTypedPath
                };

                btnOpen = new Button(fileSelected == null ? "Ac" : "Sec", 556, BarY, 54, BarHeight)
                {
                    ClickAction = OpenSelectedItem
                };

                btnRefresh = new Button("Yenile", 614, BarY, 76, BarHeight)
                {
                    ClickAction = () =>
                    {
                        LoadDirectory(currentPath);
                    }
                };

                lblPlacesTitle = new Label("Diskler ve Konumlar", PlacesX + 2, PlacesY - 2);
                lblFilesTitle = new Label("Klasor Icerigi", FilesX + 2, FilesY - 2);
                lblStatus = new Label("Hazir", 12, FilesY + FilesHeight + 10);

                Window.AddControl(btnBack);
                Window.AddControl(txtPath);
                Window.AddControl(btnGo);
                Window.AddControl(btnOpen);
                Window.AddControl(btnRefresh);
                Window.AddControl(lblPlacesTitle);
                Window.AddControl(lblFilesTitle);
                Window.AddControl(lblStatus);

                BuildPlacesSidebar();

                fsChangedHandler = () =>
                {
                    BuildPlacesSidebar();
                    LoadDirectory(currentPath);
                };
                FileSystemManager.Subscribe(fsChangedHandler);

                LoadDirectory(currentPath);
                BuildContextMenu();
                Window.UpdateSize();
                Init.MarkSceneDirty();
            }
            catch
            {
                SetStatus("Baslatma hatasi!");
                ShowAlert("Hata", "Dosya Yoneticisi baslatilamadi.");
            }
        }

        private void ShowAlert(string title, string message)
        {
            AppManager.Run(new MessageBox(
                title: title,
                message: message,
                showInput: false,
                confirmBtnText: "Tamam",
                cancelBtnText: "Kapat"
            ));
        }

        private void InitUserPath()
        {
            try
            {
                if (!string.IsNullOrEmpty(initialPathOverride) && FileSystemManager.DirectoryExists(initialPathOverride))
                    currentPath = FileSystemManager.ResolvePath(initialPathOverride);
                else if (UserManager.IsLoggedIn && !string.IsNullOrEmpty(UserManager.HomeDirectory) && FileSystemManager.DirectoryExists(UserManager.HomeDirectory))
                    currentPath = FileSystemManager.ResolvePath(UserManager.HomeDirectory);
                else if (FileSystemManager.DirectoryExists("/mnt"))
                    currentPath = "/mnt";
                else
                    currentPath = "/";
            }
            catch
            {
                currentPath = "/";
            }

            FixPath();
        }

        private void FixPath()
        {
            if (string.IsNullOrWhiteSpace(currentPath))
            {
                currentPath = "/";
                return;
            }

            currentPath = FileSystemManager.ResolvePath(currentPath);
        }

        private void NavigateToHome()
        {
            if (UserManager.IsLoggedIn && !string.IsNullOrEmpty(UserManager.HomeDirectory))
            {
                string home = FileSystemManager.ResolvePath(UserManager.HomeDirectory);
                if (FileSystemManager.DirectoryExists(home))
                {
                    LoadDirectory(home);
                    return;
                }
            }

            LoadDirectory("/");
        }

        private void NavigateToTypedPath()
        {
            string target = txtPath?.Text ?? "/";
            if (string.IsNullOrWhiteSpace(target))
                target = "/";

            string resolved = FileSystemManager.ResolvePath(target.Trim());
            if (!FileSystemManager.DirectoryExists(resolved))
            {
                ShowAlert("Klasor Bulunamadi", "Girilen yol mevcut degil.");
                return;
            }

            LoadDirectory(resolved);
        }

        private void PromptNavigatePath()
        {
            AppManager.Run(new MessageBox(
                title: "Yola Git",
                message: "Gitmek istediginiz klasor yolu:",
                showInput: true,
                defaultInput: currentPath,
                confirmBtnText: "Git",
                cancelBtnText: "Iptal",
                onConfirm: (input) =>
                {
                    if (string.IsNullOrWhiteSpace(input))
                    {
                        ShowAlert("Gecersiz Yol", "Klasor yolu bos olamaz.");
                        return;
                    }

                    string resolved = FileSystemManager.ResolvePath(input.Trim());
                    if (!FileSystemManager.DirectoryExists(resolved))
                    {
                        ShowAlert("Klasor Bulunamadi", "Belirtilen klasor bulunamadi.");
                        return;
                    }

                    LoadDirectory(resolved);
                    Init.MarkSceneDirty();
                }
            ));
        }

        /// <summary>
        /// Sol panel: Sadece sabit konumları (Home ve / altındaki dizinler) listeler.
        /// </summary>

        private void BuildPlacesSidebar()
        {
            if (Window == null) return;

            placePaths.Clear();
            if (lstPlaces == null)
                lstPlaces = new ListBox(PlacesX, PlacesY + 20, PlacesWidth, PlacesHeight - 20);
            else
                lstPlaces.Clear();

            lstPlaces.ItemIconProvider = (index, _) =>
            {
                if (index < 0 || index >= placePaths.Count) return null;
                string path = placePaths[index];
                string home = UserManager.IsLoggedIn && !string.IsNullOrEmpty(UserManager.HomeDirectory) ? FileSystemManager.ResolvePath(UserManager.HomeDirectory) : "";
                bool isHome = path == home && path != "/";
                return AppIconLibrary.GetFileIcon(path, true, !isHome);
            };

            if (UserManager.IsLoggedIn && !string.IsNullOrEmpty(UserManager.HomeDirectory))
            {
                string home = FileSystemManager.ResolvePath(UserManager.HomeDirectory);
                if (FileSystemManager.DirectoryExists(home))
                {
                    lstPlaces.AddItem("Home");
                    placePaths.Add(home);
                }
            }

            foreach (var mount in StorageManager.MountedFileSystems)
            {
                string path = FileSystemManager.ResolvePath(mount.MountPoint);
                if (placePaths.Contains(path)) continue;

                string label = path == "/mnt" ? "Sistem" : path == "/bootmedia" ? "Boot Medyasi" : "Disk: " + Shorten(ExtractName(path), 13);
                lstPlaces.AddItem(label);
                placePaths.Add(path);
            }

            lstPlaces.OnSelectedIndexChanged = (idx, _) =>
            {
                if (idx < 0 || idx >= placePaths.Count) return;
                string target = placePaths[idx];
                if (!string.IsNullOrEmpty(target) && FileSystemManager.DirectoryExists(target))
                    LoadDirectory(target);
            };

            if (!Window.Controls.Contains(lstPlaces))
                Window.AddControl(lstPlaces);
        }

        private void LoadDirectory(string path)
        {
            string targetPath = string.IsNullOrWhiteSpace(path) ? "/" : FileSystemManager.ResolvePath(path);

            if (!PermissionManager.CanRead(targetPath))
            {
                SetStatus("Yetki isteniyor...");
                Init.MarkSceneDirty();
                Polkit.RequestAuthorization(
                    PermissionManager.GetRequiredReadAction(targetPath),
                    "Dosya yoneticisinde korumali bir konumu goruntulemek icin.",
                    granted =>
                    {
                        if (!AppManager.apps.Contains(this))
                            return;

                        if (granted)
                            LoadDirectory(targetPath);
                        else
                        {
                            if (txtPath != null)
                                txtPath.Text = currentPath;
                            SetStatus("Korumali konuma erisim reddedildi.");
                            ShowAlert("Erisim Reddedildi", "Bu klasoru okuma izniniz yok.");
                        }
                    });
                return;
            }

            currentPath = targetPath;
            FixPath();
            selectedIndex = -1;
            lastClickTicks = 0;

            if (txtPath != null)
                txtPath.Text = currentPath;

            if (lblFilesTitle != null)
                lblFilesTitle.Text = "Klasor: " + Shorten(currentPath, 42);

            if (lstFiles == null)
            {
                lstFiles = new ListView(FilesX, FilesY + 20, FilesWidth, FilesHeight - 20);
                lstFiles.Columns.Add("Ad");
                lstFiles.Columns.Add("Tur");
            }
            else
                lstFiles.Clear();
            lstFiles.ItemIconProvider = (index, _) =>
            {
                if (index < 0 || index >= visibleItems.Count)
                    return null;

                ItemEntry entry = visibleItems[index];
                return AppIconLibrary.GetFileIcon(
                    entry.Path,
                    entry.IsDirectory,
                    entry.IsDirectory && currentPath == "/");
            };
            SyncMaximizedLayout();

            currentItems.Clear();
            visibleItems.Clear();
            try
            {
                string[]? dirs = FileSystemManager.GetDirectories(currentPath);
                if (dirs != null)
                {
                    for (int i = 0; i < dirs.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(dirs[i]))
                            currentItems.Add(new ItemEntry { Path = dirs[i], IsDirectory = true });
                    }
                }
            }
            catch
            {
            }

            try
            {
                string[]? files = FileSystemManager.GetFiles(currentPath);
                if (files != null)
                {
                    for (int i = 0; i < files.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(files[i]))
                            currentItems.Add(new ItemEntry { Path = files[i], IsDirectory = false });
                    }
                }
            }
            catch
            {
            }

            for (int i = 0; i < currentItems.Count; i++)
            {
                ItemEntry entry = currentItems[i];
                string cleanName = ExtractName(entry.Path);
                string displayName = entry.IsDirectory && currentPath == "/"
                    ? "Disk: " + cleanName
                    : cleanName;
                string type = entry.IsDirectory
                    ? "Klasor"
                    : string.IsNullOrEmpty(Path.GetExtension(entry.Path))
                        ? "Dosya"
                        : Path.GetExtension(entry.Path);
                lstFiles.AddRow(Shorten(displayName, 50), type);
                visibleItems.Add(entry);
            }

            SetStatus(currentItems.Count == 0
                ? "Bos klasor"
                : fileSelected == null
                    ? $"{currentItems.Count} oge (acmak icin cift tiklayin)"
                    : $"{currentItems.Count} oge (dosya secmek icin cift tiklayin)");

            lstFiles.OnSelectedIndexChanged = (index, values) =>
            {
                if (index < 0 || index >= visibleItems.Count)
                    return;

                long now = DateTime.Now.Ticks;
                bool isDoubleClick = (selectedIndex == index) && ((now - lastClickTicks) <= DoubleClickMaxTicks);

                selectedIndex = index;
                lastClickTicks = now;

                ItemEntry entry = visibleItems[index];
                SetStatus("Secildi: " + Shorten(ExtractName(entry.Path), 42));

                if (isDoubleClick)
                {
                    lastClickTicks = 0;
                    OpenItem(entry);
                }

                Init.MarkSceneDirty();
            };

            AttachFilesListBox();
            Init.MarkSceneDirty();
        }

        private void OpenSelectedItem()
        {
            if (selectedIndex < 0 || selectedIndex >= visibleItems.Count)
            {
                SetStatus(fileSelected == null ? "Acmak icin bir oge secin." : "Secmek icin bir dosya secin.");
                ShowAlert("Secim Yapilmadi", fileSelected == null
                    ? "Lutfen acmak icin bir dosya veya klasor secin."
                    : "Lutfen secmek icin bir dosya secin.");
                return;
            }

            OpenItem(visibleItems[selectedIndex]);
        }

        private void CopySelectedItem()
        {
            if (selectedIndex < 0 || selectedIndex >= visibleItems.Count)
            {
                SetStatus("Kopyalamak icin bir oge secin.");
                ShowAlert("Secim Yapilmadi", "Lutfen kopyalamak icin bir dosya veya klasor secin.");
                return;
            }

            ItemEntry selected = visibleItems[selectedIndex];
            copiedItemPath = FileSystemManager.ResolvePath(selected.Path);
            copiedItemIsDirectory = selected.IsDirectory;
            SetStatus("Kopyalandi: " + Shorten(ExtractName(copiedItemPath), 42));
        }

        private void PasteCopiedItem()
        {
            if (string.IsNullOrEmpty(copiedItemPath))
            {
                SetStatus("Once kopyalanacak bir oge secin.");
                ShowAlert("Pano Bos", "Once Dosya > Kopyala komutunu kullanin.");
                return;
            }

            string sourcePath = FileSystemManager.ResolvePath(copiedItemPath);
            if (!PermissionManager.CanRead(sourcePath))
            {
                Polkit.RequestAuthorization(
                    PermissionManager.GetRequiredReadAction(sourcePath),
                    "Kopyalanan korumali ogeyi okumak icin.",
                    granted =>
                    {
                        if (!AppManager.apps.Contains(this))
                            return;
                        if (granted)
                            PasteCopiedItem();
                        else
                            SetStatus("Korumali kaynaga erisim reddedildi.");
                    });
                return;
            }

            bool sourceExists = copiedItemIsDirectory
                ? FileSystemManager.DirectoryExists(sourcePath)
                : FileSystemManager.FileExists(sourcePath);
            if (!sourceExists)
            {
                SetStatus("Kopyalanacak oge artik mevcut degil.");
                ShowAlert("Kopyalama Hatasi", "Kaynak oge bulunamadi.");
                return;
            }

            string copyName = GetCopyName(sourcePath, copiedItemIsDirectory);
            string destinationPath = CombinePath(currentPath, copyName);
            if (RequestProtectedWrite(currentPath, "Bu konuma oge kopyalamak icin.", PasteCopiedItem))
                return;
            bool pausedFileSystemRefresh = false;

            try
            {
                if (!PermissionManager.CanWrite(currentPath))
                    throw new UnauthorizedAccessException("Hedef klasore yazma izniniz yok.");

                if (copiedItemIsDirectory)
                {
                    string sourcePrefix = sourcePath.TrimEnd('/');
                    string destination = FileSystemManager.ResolvePath(destinationPath).TrimEnd('/');
                    if (destination.Equals(sourcePrefix, StringComparison.OrdinalIgnoreCase) ||
                        destination.StartsWith(sourcePrefix + "/", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Bir klasor kendi icine kopyalanamaz.");
                }

                if (fsChangedHandler != null)
                {
                    FileSystemManager.Unsubscribe(fsChangedHandler);
                    pausedFileSystemRefresh = true;
                }

                if (copiedItemIsDirectory)
                    CopyDirectoryRecursive(sourcePath, destinationPath);
                else
                    FileSystemManager.CopyFile(sourcePath, destinationPath, false);
            }
            catch (Exception ex)
            {
                SetStatus("Kopyalama basarisiz.");
                LoadDirectory(currentPath);
                DesktopManager.RefreshIcons();
                ShowAlert("Kopyalama Hatasi", ex.Message);
                return;
            }
            finally
            {
                if (pausedFileSystemRefresh && fsChangedHandler != null)
                    FileSystemManager.Subscribe(fsChangedHandler);
            }

            DesktopManager.RefreshIcons();
            LoadDirectory(currentPath);
            SetStatus("Kopyalandi: " + Shorten(copyName, 42));
        }

        private void CopyDirectoryRecursive(string sourcePath, string destinationPath)
        {
            FileSystemManager.CreateDirectory(destinationPath);

            string[]? files = FileSystemManager.GetFiles(sourcePath);
            if (files != null)
            {
                for (int i = 0; i < files.Length; i++)
                {
                    string file = files[i];
                    FileSystemManager.CopyFile(
                        file,
                        CombinePath(destinationPath, ExtractName(file)),
                        false);
                }
            }

            string[]? directories = FileSystemManager.GetDirectories(sourcePath);
            if (directories != null)
            {
                for (int i = 0; i < directories.Length; i++)
                {
                    string directory = directories[i];
                    CopyDirectoryRecursive(
                        directory,
                        CombinePath(destinationPath, ExtractName(directory)));
                }
            }
        }

        private void OpenItem(ItemEntry entry)
        {
            string resolved = FileSystemManager.ResolvePath(entry.Path);

            if (!PermissionManager.CanRead(resolved))
            {
                Polkit.RequestAuthorization(
                    PermissionManager.GetRequiredReadAction(resolved),
                    "Dosya yoneticisinde korumali bir ogeyi acmak icin.",
                    granted =>
                    {
                        if (!AppManager.apps.Contains(this))
                            return;
                        if (granted)
                            OpenItem(entry);
                        else
                            SetStatus("Korumali ogeye erisim reddedildi.");
                    });
                return;
            }

            if (entry.IsDirectory)
            {
                LoadDirectory(resolved);
            }
            else if (fileSelected != null)
            {
                fileSelected(resolved);
                AppManager.Close(this);
            }
            else if (resolved.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                AppManager.Run(new ImageViewer(resolved));
                SetStatus("Acildi: " + Shorten(ExtractName(resolved), 42));
                Init.MarkSceneDirty();
            }
            else
            {
                AppManager.Run(new Notepad(resolved));
                SetStatus("Acildi: " + Shorten(ExtractName(resolved), 42));
                Init.MarkSceneDirty();
            }
        }

        private void CreateNewFolder()
        {
            if (RequestProtectedWrite(currentPath, "Bu konumda klasor olusturmak icin.", CreateNewFolder))
                return;

            try
            {
                if (!PermissionManager.CanWrite(currentPath))
                {
                    SetStatus("Yazma izni yok.");
                    ShowAlert("Yetki Hatasi", "Bu klasore yeni klasor olusturma izniniz yok.");
                    return;
                }

                string suggestedName = GetUniqueName("YeniKlasor", "");

                AppManager.Run(new MessageBox(
                    title: "Yeni Klasor",
                    message: "Klasor adini girin:",
                    showInput: true,
                    defaultInput: suggestedName,
                    confirmBtnText: "Olustur",
                    cancelBtnText: "Iptal",
                    onConfirm: (input) =>
                    {
                        try
                        {
                            string cleanName = SanitizeEntryName(input);
                            if (string.IsNullOrEmpty(cleanName))
                            {
                                SetStatus("Gecersiz klasor adi.");
                                ShowAlert("Gecersiz Ad", "Lutfen gecerli bir klasor adi girin.");
                                return;
                            }

                            string targetPath = CombinePath(currentPath, cleanName);
                            if (FileSystemManager.DirectoryExists(targetPath) || FileSystemManager.FileExists(targetPath))
                            {
                                SetStatus("Bu isim zaten mevcut.");
                                ShowAlert("Zaten Mevcut", "Bu isimde bir oge zaten var.");
                                return;
                            }

                            FileSystemManager.CreateDirectory(targetPath);
                            SetStatus("Olusturuldu: " + cleanName);
                            Init.MarkSceneDirty();
                        }
                        catch (Exception ex)
                        {
                            SetStatus("Klasor olusturulamadi.");
                            ShowAlert("Hata", "Klasor olusturulamadi: " + ex.Message);
                        }
                    }
                ));
            }
            catch
            {
                SetStatus("Klasor olusturulamadi.");
                ShowAlert("Hata", "Klasor olusturma penceresi acilamadi.");
            }
        }

        private void CreateNewFile()
        {
            if (RequestProtectedWrite(currentPath, "Bu konumda dosya olusturmak icin.", CreateNewFile))
                return;

            try
            {
                if (!PermissionManager.CanWrite(currentPath))
                {
                    SetStatus("Yazma izni yok.");
                    ShowAlert("Yetki Hatasi", "Bu klasore yeni dosya olusturma izniniz yok.");
                    return;
                }

                string suggestedName = GetUniqueName("yeni", ".txt");

                AppManager.Run(new MessageBox(
                    title: "Yeni Dosya",
                    message: "Dosya adini girin:",
                    showInput: true,
                    defaultInput: suggestedName,
                    confirmBtnText: "Olustur",
                    cancelBtnText: "Iptal",
                    onConfirm: (input) =>
                    {
                        try
                        {
                            string cleanName = SanitizeEntryName(input);
                            if (string.IsNullOrEmpty(cleanName))
                            {
                                SetStatus("Gecersiz dosya adi.");
                                ShowAlert("Gecersiz Ad", "Lutfen gecerli bir dosya adi girin.");
                                return;
                            }

                            string targetPath = CombinePath(currentPath, cleanName);
                            if (FileSystemManager.FileExists(targetPath) || FileSystemManager.DirectoryExists(targetPath))
                            {
                                SetStatus("Bu isim zaten mevcut.");
                                ShowAlert("Zaten Mevcut", "Bu isimde bir oge zaten var.");
                                return;
                            }

                            FileSystemManager.CreateFile(targetPath);
                            SetStatus("Olusturuldu: " + cleanName);
                            Init.MarkSceneDirty();
                        }
                        catch (Exception ex)
                        {
                            SetStatus("Dosya olusturulamadi.");
                            ShowAlert("Hata", "Dosya olusturulamadi: " + ex.Message);
                        }
                    }
                ));
            }
            catch
            {
                SetStatus("Dosya olusturulamadi.");
                ShowAlert("Hata", "Dosya olusturma penceresi acilamadi.");
            }
        }

        private void RenameSelectedItem()
        {
            if (selectedIndex < 0 || selectedIndex >= visibleItems.Count)
            {
                SetStatus("Yeniden adlandirmak icin bir oge secin.");
                ShowAlert("Secim Yapilmadi", "Lutfen yeniden adlandirmak icin bir dosya veya klasor secin.");
                return;
            }

            ItemEntry target = visibleItems[selectedIndex];
            string targetPath = FileSystemManager.ResolvePath(target.Path);
            if (RequestProtectedWrite(targetPath, "Bu ogeyi yeniden adlandirmak icin.", RenameSelectedItem))
                return;
            string targetName = ExtractName(targetPath);

            AppManager.Run(new MessageBox(
                title: "Yeniden Adlandir",
                message: $"'{Shorten(targetName, 26)}' icin yeni ad:",
                defaultInput: targetName,
                showInput: true,
                confirmBtnText: "Kaydet",
                cancelBtnText: "Iptal",
                onConfirm: (newName) =>
                {
                    if (string.IsNullOrWhiteSpace(newName)) return;
                    string cleanName = newName.Trim();
                    if (cleanName == targetName) return;

                    try
                    {
                        string parentDir = Path.GetDirectoryName(targetPath) ?? currentPath;
                        string newPath = CombinePath(parentDir, cleanName);

                        if (!PermissionManager.CanWrite(targetPath) || !PermissionManager.CanCreate(newPath))
                            throw new UnauthorizedAccessException("Yeniden adlandirma icin yetkiniz yok.");

                        if (target.IsDirectory)
                            Directory.Move(targetPath, newPath);
                        else
                            File.Move(targetPath, newPath);

                        FileSystemManager.NotifyChanged();
                        DesktopManager.RefreshIcons();
                        LoadDirectory(currentPath);
                        SetStatus("Yeniden adlandirildi: " + Shorten(cleanName, 42));
                    }
                    catch (Exception ex)
                    {
                        SetStatus("Yeniden adlandirma basarisiz.");
                        ShowAlert("Hata", "Yeniden adlandirilamadi: " + ex.Message);
                    }
                }));
        }

        private void DeleteSelectedItem()
        {
            if (selectedIndex < 0 || selectedIndex >= visibleItems.Count)
            {
                SetStatus("Silmek icin bir oge secin.");
                ShowAlert("Secim Yapilmadi", "Lutfen silmek icin bir dosya veya klasor secin.");
                return;
            }

            ItemEntry target = visibleItems[selectedIndex];
            string targetPath = FileSystemManager.ResolvePath(target.Path);
            if (RequestProtectedWrite(targetPath, "Bu ogeyi silmek icin.", DeleteSelectedItem))
                return;
            string targetName = ExtractName(targetPath);

            AppManager.Run(new MessageBox(
                title: "Silmeyi Onayla",
                message: $"'{Shorten(targetName, 26)}' silinsin mi?",
                showInput: false,
                confirmBtnText: "Sil",
                cancelBtnText: "Iptal",
                onConfirm: (_) =>
                {
                    try
                    {
                        if (target.IsDirectory)
                        {
                            if (FileSystemManager.DirectoryExists(targetPath))
                                FileSystemManager.DeleteDirectory(targetPath, true);
                        }
                        else
                        {
                            if (FileSystemManager.FileExists(targetPath))
                                FileSystemManager.DeleteFile(targetPath);
                        }

                        selectedIndex = -1;
                        lastClickTicks = 0;
                        SetStatus("Silindi: " + Shorten(targetName, 42));
                        Init.MarkSceneDirty();
                    }
                    catch (Exception ex)
                    {
                        SetStatus("Silme islemi basarisiz.");
                        ShowAlert("Hata", "Silinemedi: " + ex.Message);
                    }
                }
            ));
        }

        private string CombinePath(string baseDir, string name)
        {
            string trimmed = string.IsNullOrEmpty(baseDir) ? "/" : baseDir.TrimEnd('/');
            return string.IsNullOrEmpty(trimmed) ? "/" + name : trimmed + "/" + name;
        }

        private bool RequestProtectedWrite(string path, string reason, Action retry)
        {
            if (PermissionManager.CanWrite(path))
                return false;

            SetStatus("Yetki isteniyor...");
            Polkit.RequestAuthorization(
                PermissionManager.GetRequiredWriteAction(path),
                reason,
                granted =>
                {
                    if (!AppManager.apps.Contains(this))
                        return;

                    if (granted)
                        retry();
                    else
                    {
                        SetStatus("Yetki verilmedi.");
                        ShowAlert("Erisim Reddedildi", "Bu islem icin gerekli yetki verilmedi.");
                    }
                });
            return true;
        }

        private string SanitizeEntryName(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "";

            string cleaned = raw.Trim().Replace('/', '_').Replace('\\', '_');
            if (cleaned == "." || cleaned == "..")
                return "";

            return cleaned;
        }

        private string GetCopyName(string sourcePath, bool isDirectory)
        {
            string name = ExtractName(sourcePath);

            // Hedef dizin currentPath ise aynı isimde dosya/klasör yoksa ek ekleme
            string candidatePath = CombinePath(currentPath, name);
            bool exists = FileSystemManager.DirectoryExists(candidatePath) ||
                          FileSystemManager.FileExists(candidatePath);

            if (!exists)
                return name;

            if (isDirectory)
                return GetUniqueName(name + " - Kopya", "");

            int extensionStart = name.LastIndexOf('.');
            string extension = extensionStart > 0 ? name.Substring(extensionStart) : "";
            string baseName = extension.Length == 0 ? name : name.Substring(0, extensionStart);

            return GetUniqueName(baseName + " - Kopya", extension);
        }

        private string GetUniqueName(string baseName, string extension)
        {
            string candidate = baseName + extension;
            int counter = 1;

            while (true)
            {
                string full = CombinePath(currentPath, candidate);
                bool exists = FileSystemManager.DirectoryExists(full) || FileSystemManager.FileExists(full);

                if (!exists)
                    return candidate;

                candidate = $"{baseName} ({counter}){extension}";
                counter++;
            }
        }

        private void AttachFilesListBox()
        {
            if (Window != null && lstFiles != null && !Window.Controls.Contains(lstFiles))
                Window.AddControl(lstFiles);
        }

        private void BuildContextMenu()
        {
            if (Window == null) return;
            var menu = new ContextMenu();
            Window.SetContextMenu(menu);
            Window.ContextMenuOpening = (mx, my) =>
            {
                if (lstFiles == null || fileSelected != null)
                {
                    menu.ClearItems();
                    menu.AddItem("Yeni Klasor", CreateNewFolder);
                    menu.AddItem("Yeni Dosya", CreateNewFile);
                    menu.AddSeparator();
                    menu.AddItem("Yenile", () => LoadDirectory(currentPath));
                    return;
                }
                int listX = Window.X + lstFiles.X;
                int listY = Window.Y + Window.TitleBarHeight + Window.ContentTop + lstFiles.Y;
                int index = lstFiles.GetRowIndexAtAbsolute(mx, my, listX, listY);
                menu.ClearItems();
                if (index >= 0 && index < visibleItems.Count)
                {
                    selectedIndex = index;
                    lastClickTicks = 0;
                    lstFiles.SelectIndex(index);
                    lastClickTicks = 0;
                    ItemEntry entry = visibleItems[index];
                    menu.AddItem(entry.IsDirectory ? "Klasoru Ac" : "Dosyayi Ac", OpenSelectedItem);
                    menu.AddItem("Kopyala", CopySelectedItem);
                    menu.AddSeparator();
                    menu.AddItem("Yeniden Adlandir", RenameSelectedItem);
                    menu.AddItem("Sil", DeleteSelectedItem);
                }
                else
                {
                    selectedIndex = -1;
                    lstFiles.SelectIndex(-1);
                    menu.AddItem("Yeni Klasor", CreateNewFolder);
                    menu.AddItem("Yeni Dosya", CreateNewFile);
                    menu.AddItem("Yapistir", PasteCopiedItem, enabled: !string.IsNullOrEmpty(copiedItemPath));
                    menu.AddSeparator();
                    menu.AddItem("Yenile", () => LoadDirectory(currentPath));
                }
            };
        }

        private void SyncMaximizedLayout()
        {
            if (Window == null || (!Window.IsMaximized && !Window.IsSnapped) || lstFiles == null)
                return;

            int contentHeight = Math.Max(1, Window.Height - Window.TitleBarHeight - Window.ContentTop);
            int statusY = Math.Max(FilesY + 30, contentHeight - 24);
            if (lblStatus != null)
            {
                lblStatus.X = 12;
                lblStatus.Y = statusY;
                lblStatus.Width = Math.Max(100, Window.Width - 24);
            }

            lstFiles.X = FilesX;
            lstFiles.Y = FilesY + 20;
            lstFiles.Width = Math.Max(160, Window.Width - FilesX - 10);
            lstFiles.Height = Math.Max(100, statusY - lstFiles.Y - 8);

            if (lstPlaces != null)
            {
                lstPlaces.X = PlacesX;
                lstPlaces.Y = PlacesY + 20;
                lstPlaces.Width = PlacesWidth;
                lstPlaces.Height = lstFiles.Height;
            }
        }

        private void DoNavigateBack()
        {
            try
            {
                string path = FileSystemManager.ResolvePath(currentPath);
                if (path == "/")
                    return;

                int lastSlash = path.LastIndexOf('/');
                string parent = lastSlash <= 0 ? "/" : path.Substring(0, lastSlash);

                LoadDirectory(parent);
            }
            catch
            {
                LoadDirectory("/");
            }
        }

        private string ExtractName(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath))
                return "";

            string path = fullPath.TrimEnd('/');
            if (path == "/")
                return "/";

            int index = path.LastIndexOf('/');
            return index >= 0 && index < path.Length - 1 ? path.Substring(index + 1) : path;
        }

        private string Shorten(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text))
                return "";

            return text.Length <= maxLen ? text : text.Substring(0, maxLen - 3) + "...";
        }

        private void SetStatus(string msg)
        {
            if (lblStatus != null)
                lblStatus.Text = msg;
        }

        public override bool OnKeyDown(KeyEvent keyEvent)
        {
            if (fileSelected != null || txtPath?.Focused == true)
                return false;

            bool ctrlDown = KeyboardManager.ControlPressed || (keyEvent.Modifiers & ConsoleModifiers.Control) != 0;
            bool altDown = (keyEvent.Modifiers & ConsoleModifiers.Alt) != 0;
            string key = keyEvent.Key.ToString();
            char lowerChar = char.ToLowerInvariant(keyEvent.KeyChar);

            if (ctrlDown)
            {
                if (keyEvent.Key == Key.C || lowerChar == 'c' || keyEvent.KeyChar == '\x03')
                {
                    CopySelectedItem();
                    return true;
                }

                if (keyEvent.Key == Key.V || lowerChar == 'v' || keyEvent.KeyChar == '\x16')
                {
                    PasteCopiedItem();
                    return true;
                }
            }

            if (key == "F2")
            {
                RenameSelectedItem();
                return true;
            }

            if (key == "Delete")
            {
                DeleteSelectedItem();
                return true;
            }

            if (key == "F5")
            {
                LoadDirectory(currentPath);
                return true;
            }

            if (altDown && (key == "UpArrow" || key == "Up"))
            {
                DoNavigateBack();
                return true;
            }

            return false;
        }

        private class ItemEntry
        {
            public string Path { get; set; } = "";
            public bool IsDirectory { get; set; }
        }

        public override void Close()
        {
            if (fsChangedHandler != null)
            {
                FileSystemManager.Unsubscribe(fsChangedHandler);
                fsChangedHandler = null;
            }

            selectedIndex = -1;
            lastClickTicks = 0;
            copiedItemPath = null;
            visibleItems.Clear();
            currentItems.Clear();
            placePaths.Clear();
        }
    }
}