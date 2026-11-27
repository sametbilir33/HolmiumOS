using System;
using System.Collections.Generic;
using System.IO;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Shell;

namespace HolmiumOS.GUI.Apps
{
    public class FileManager : AppBase
    {
        private Button? btnBack;
        private TextBox? txtPath;
        private Button? btnGo;
        private Button? btnRefresh;
        private Button? btnNewFolder;
        private Button? btnNewFile;
        private Button? btnOpen;
        private Button? btnDelete;
        private Label? lblStatus;
        private ListBox? lstFiles;

        private string currentPath = "/";
        private int scrollOffset = 0;
        private int selectedIndex = -1;
        private long lastClickTicks = 0;
        private const long DoubleClickMaxTicks = TimeSpan.TicksPerMillisecond * 650;
        private const int PAGE_SIZE = 9;
        private string? initialPathOverride;

        private readonly List<ItemEntry> currentItems = new List<ItemEntry>();
        private readonly List<ItemEntry> visibleItems = new List<ItemEntry>();

        private const int BarY = 10;
        private const int BarHeight = 44;

        private const int ListX = 10;
        private const int ListY = 64;
        private const int ListWidth = 680;
        private const int ListHeight = 350;

        private Action? fsChangedHandler;

        public FileManager() : base("Dosyalar")
        {
        }

        public FileManager(string? initialPath = null) : base("Dosyalar")
        {
            initialPathOverride = initialPath;
        }

        public override void Load()
        {
            try
            {
                if (Window == null)
                    return;

                Window.Title = "Dosyalar";
                InitUserPath();

                btnBack = new Button("<", 10, BarY, 36, BarHeight);
                btnBack.ClickAction = DoNavigateBack;

                txtPath = new TextBox(50, BarY, 214, BarHeight);
                txtPath.Text = currentPath;
                txtPath.MaxLength = 120;

                btnGo = new Button("Git", 268, BarY, 44, BarHeight);
                btnGo.ClickAction = NavigateToTypedPath;

                btnOpen = new Button("Ac", 316, BarY, 52, BarHeight);
                btnOpen.ClickAction = OpenSelectedItem;

                btnNewFolder = new Button("+ Klasor", 372, BarY, 94, BarHeight);
                btnNewFolder.ClickAction = CreateNewFolder;

                btnNewFile = new Button("+ Dosya", 470, BarY, 84, BarHeight);
                btnNewFile.ClickAction = CreateNewFile;

                btnDelete = new Button("x", 558, BarY, 38, BarHeight);
                btnDelete.ClickAction = DeleteSelectedItem;

                btnRefresh = new Button("R", 600, BarY, 44, BarHeight);
                btnRefresh.ClickAction = () => LoadDirectory(currentPath);

                Button btnPathBox = new Button("Yol", 648, BarY, 42, BarHeight);
                btnPathBox.ClickAction = PromptNavigatePath;

                lblStatus = new Label("Hazir", 12, ListY + ListHeight + 12);

                Window.AddControl(btnBack);
                Window.AddControl(txtPath);
                Window.AddControl(btnGo);
                Window.AddControl(btnOpen);
                Window.AddControl(btnNewFolder);
                Window.AddControl(btnNewFile);
                Window.AddControl(btnDelete);
                Window.AddControl(btnRefresh);
                Window.AddControl(btnPathBox);
                Window.AddControl(lblStatus);

                fsChangedHandler = () => LoadDirectory(currentPath);
                FileSystemManager.Subscribe(fsChangedHandler);

                LoadDirectory(currentPath);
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

            scrollOffset = 0;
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

                    scrollOffset = 0;
                    LoadDirectory(resolved);
                    Init.MarkSceneDirty();
                }
            ));
        }

        private void LoadDirectory(string path)
        {
            currentPath = FileSystemManager.ResolvePath(path);
            FixPath();
            selectedIndex = -1;
            lastClickTicks = 0;

            if (txtPath != null)
                txtPath.Text = currentPath;

            if (lstFiles != null && Window != null)
            {
                Window.Controls.Remove(lstFiles);
                lstFiles = null;
            }

            lstFiles = new ListBox(ListX, ListY, ListWidth, ListHeight);
            currentItems.Clear();
            visibleItems.Clear();

            try
            {
                if (!PermissionManager.CanRead(currentPath))
                {
                    SetStatus("Bu klasore erisim izniniz yok.");
                    AttachListBoxToWindow();
                    Init.MarkSceneDirty();
                    ShowAlert("Erisim Reddedildi", "Bu klasoru okuma izniniz yok.");
                    return;
                }
            }
            catch
            {
            }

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

            scrollOffset = Math.Max(0, Math.Min(scrollOffset, Math.Max(0, currentItems.Count - PAGE_SIZE)));
            int endLimit = Math.Min(scrollOffset + PAGE_SIZE, currentItems.Count);

            for (int i = scrollOffset; i < endLimit; i++)
            {
                ItemEntry entry = currentItems[i];
                string cleanName = ExtractName(entry.Path);
                string tag = entry.IsDirectory ? "[D]" : "[F]";
                lstFiles.AddItem($"{tag}  {Shorten(cleanName, 58)}");
                visibleItems.Add(entry);
            }

            SetStatus(currentItems.Count == 0
                ? "Bos klasor"
                : $"{currentItems.Count} oge (acmak icin cift tiklayin)");

            lstFiles.OnSelectedIndexChanged = (index, text) =>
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

            AttachListBoxToWindow();
            Init.MarkSceneDirty();
        }

        private void OpenSelectedItem()
        {
            if (selectedIndex < 0 || selectedIndex >= visibleItems.Count)
            {
                SetStatus("Acmak icin bir oge secin.");
                ShowAlert("Secim Yapilmadi", "Lutfen acmak icin bir dosya veya klasor secin.");
                return;
            }

            OpenItem(visibleItems[selectedIndex]);
        }

        private void OpenItem(ItemEntry entry)
        {
            string resolved = FileSystemManager.ResolvePath(entry.Path);

            if (entry.IsDirectory)
            {
                scrollOffset = 0;
                LoadDirectory(resolved);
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
            try
            {
                if (!PermissionManager.CanWrite(currentPath))
                {
                    SetStatus("Yazma izni yok.");
                    ShowAlert("Yetki Hatasi", "Bu klasore yeni klasor olusturma izniniz yok.");
                    return;
                }

                string suggestedName = GetUniqueName("YeniKlasor", "", isDirectory: true);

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
            try
            {
                if (!PermissionManager.CanWrite(currentPath))
                {
                    SetStatus("Yazma izni yok.");
                    ShowAlert("Yetki Hatasi", "Bu klasore yeni dosya olusturma izniniz yok.");
                    return;
                }

                string suggestedName = GetUniqueName("yeni", ".txt", isDirectory: false);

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

        private string SanitizeEntryName(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "";

            string cleaned = raw.Trim().Replace('/', '_').Replace('\\', '_');
            if (cleaned == "." || cleaned == "..")
                return "";

            return cleaned;
        }

        private string GetUniqueName(string baseName, string extension, bool isDirectory)
        {
            string candidate = baseName + extension;
            int counter = 1;

            while (true)
            {
                string full = CombinePath(currentPath, candidate);
                bool exists = FileSystemManager.DirectoryExists(full) || FileSystemManager.FileExists(full);

                if (!exists)
                    return candidate;

                candidate = $"{baseName}{counter}{extension}";
                counter++;
            }
        }

        private void AttachListBoxToWindow()
        {
            if (Window != null && lstFiles != null)
                Window.AddControl(lstFiles);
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

                scrollOffset = 0;
                LoadDirectory(parent);
            }
            catch
            {
                scrollOffset = 0;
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
            visibleItems.Clear();
            currentItems.Clear();
        }
    }
}