using System;
using System.Collections.Generic;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
    public class Notepad : AppBase
    {
        private class NoteDocument
        {
            public string Title = "Adsiz";
            public string? FilePath;
            public string LastSavedText = "";
            public RichTextBox Editor = null!;
        }

        private static string _clipboardText = "";

        private readonly List<NoteDocument> _docs = new List<NoteDocument>();
        private TabControl? _tabs;
        private Label? _lblStatus;
        private string? _initialFilePath;

        private NoteDocument? CurrentDoc =>
            (_tabs != null && _tabs.SelectedIndex >= 0 && _tabs.SelectedIndex < _docs.Count)
                ? _docs[_tabs.SelectedIndex]
                : (_docs.Count > 0 ? _docs[0] : null);

        public Notepad() : base("Not Defteri")
        {
        }

        public Notepad(string? filePath = null) : base("Not Defteri")
        {
            _initialFilePath = filePath;
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Not Defteri";

            var menuBar = new MenuBar(0, 0, 600, 28);

            var dosyaMenu = new MenuItem("Dosya");
            dosyaMenu.Add(new MenuItem("Yeni", NewClick, "Ctrl+N"));
            dosyaMenu.Add(new MenuItem("Yeni Sekme", () => CreateNewTab("Adsiz", "", null)));
            dosyaMenu.Add(new MenuItem("Ac", OpenClick, "Ctrl+O"));
            dosyaMenu.Add(MenuItem.Separator());
            dosyaMenu.Add(new MenuItem("Kaydet", SaveClick, "Ctrl+S"));
            dosyaMenu.Add(new MenuItem("Farkli Kaydet", SaveAsClick));

            var duzenMenu = new MenuItem("Düzen");
            duzenMenu.Add(new MenuItem("Kes", CutClick, "Ctrl+X"));
            duzenMenu.Add(new MenuItem("Kopyala", CopyClick, "Ctrl+C"));
            duzenMenu.Add(new MenuItem("Yapıştır", PasteClick, "Ctrl+V"));
            duzenMenu.Add(MenuItem.Separator());
            duzenMenu.Add(new MenuItem("Tümünü Seç", SelectAllClick, "Ctrl+A"));
            duzenMenu.Add(new MenuItem("Seçimi Kaldır", ClearSelectionClick));
            duzenMenu.Add(new MenuItem("Metni Temizle", ClearTextClick));

            menuBar.AddMenu(dosyaMenu);
            menuBar.AddMenu(duzenMenu);
            Window.SetMenuBar(menuBar);

            _tabs = new TabControl(10, 10, 580, 390);
            _tabs.SelectedIndexChanged = _ =>
            {
                UpdateWindowTitle();
                Init.MarkSceneDirty();
            };
            _tabs.OnTabCloseRequested = HandleTabCloseRequested;

            _lblStatus = new Label("Hazir", 10, 412);

            Window.AddControl(_tabs);
            Window.AddControl(_lblStatus);

            CreateNewTab("Adsiz", "", null);

            if (!string.IsNullOrEmpty(_initialFilePath))
                OpenFileDirectly(_initialFilePath);

            UpdateWindowTitle();
            Init.MarkSceneDirty();
        }

        private void CreateNewTab(string title, string content, string? path)
        {
            if (_tabs == null) return;

            var page = _tabs.AddTab(title);
            var editor = new RichTextBox(8, 8, Math.Max(200, _tabs.Width - 16), Math.Max(150, _tabs.Height - TabControl.TabHeaderHeight - 16))
            {
                Text = content ?? "",
                CaretIndex = 0,
                Focused = true
            };

            page.AddControl(editor);

            var doc = new NoteDocument
            {
                Title = title,
                FilePath = path,
                LastSavedText = content ?? "",
                Editor = editor
            };

            _docs.Add(doc);
            _tabs.SelectedIndex = _docs.Count - 1;
            _tabs.SyncTabVisibility();
        }

        private void UpdateWindowTitle()
        {
            if (Window == null) return;

            var doc = CurrentDoc;
            if (doc == null)
            {
                Window.Title = "Not Defteri";
                return;
            }

            string name = string.IsNullOrEmpty(doc.FilePath) ? "Adsiz" : ExtractName(doc.FilePath);
            string dirtyMarker = (doc.Editor.Text != doc.LastSavedText) ? "*" : "";
            doc.Title = $"{name}{dirtyMarker}";

            if (_tabs != null && _tabs.SelectedTab != null)
                _tabs.SelectedTab.Title = doc.Title;

            Window.Title = $"Not Defteri - {name}{dirtyMarker}";
        }

        public void NewClick()
        {
            var doc = CurrentDoc;
            if (doc == null) return;

            doc.Editor.Text = "";
            doc.Editor.CaretIndex = 0;
            doc.Editor.ClearSelection();
            doc.LastSavedText = "";
            doc.FilePath = null;
            UpdateWindowTitle();
            SetStatus("Yeni belge olusturuldu.");
            Init.MarkSceneDirty();
        }

        public void CutClick()
        {
            var doc = CurrentDoc;
            if (doc == null || !doc.Editor.HasSelection)
            {
                SetStatus("Kesilecek metin secilmedi.");
                return;
            }

            _clipboardText = doc.Editor.GetSelectedText();
            doc.Editor.DeleteSelection();
            UpdateWindowTitle();
            SetStatus("Kesildi.");
            Init.MarkSceneDirty();
        }

        public void CopyClick()
        {
            var doc = CurrentDoc;
            if (doc == null || !doc.Editor.HasSelection)
            {
                SetStatus("Kopyalanacak metin secilmedi.");
                return;
            }

            _clipboardText = doc.Editor.GetSelectedText();
            SetStatus("Kopyalandi.");
            Init.MarkSceneDirty();
        }

        public void PasteClick()
        {
            var doc = CurrentDoc;
            if (doc == null) return;

            if (string.IsNullOrEmpty(_clipboardText))
            {
                SetStatus("Pano bos.");
                return;
            }

            doc.Editor.InsertTextAtCaret(_clipboardText);
            UpdateWindowTitle();
            SetStatus("Yapistirildi.");
            Init.MarkSceneDirty();
        }

        public void SelectAllClick()
        {
            var doc = CurrentDoc;
            if (doc == null) return;

            doc.Editor.SelectAll();
            SetStatus("Tum metin secildi.");
            Init.MarkSceneDirty();
        }

        private void ClearSelectionClick()
        {
            var doc = CurrentDoc;
            if (doc == null) return;
            doc.Editor.ClearSelection();
            SetStatus("Secim kaldirildi.");
            Init.MarkSceneDirty();
        }

        private void ClearTextClick()
        {
            var doc = CurrentDoc;
            if (doc == null) return;
            doc.Editor.Text = "";
            doc.Editor.CaretIndex = 0;
            doc.Editor.ClearSelection();
            UpdateWindowTitle();
            SetStatus("Metin temizlendi.");
            Init.MarkSceneDirty();
        }

        public void OpenClick()
        {
            string defaultPath = NormalizePath(UserManager.IsLoggedIn ? $"{UserManager.HomeDirectory}/" : "/home/");
            MessageBox msg = new MessageBox("Dosya Ac", "Acilacak dosya yolunu girin:", true, defaultPath, OnOpenConfirm, OnCancel);
            AppManager.Run(msg);
            Init.MarkSceneDirty();
        }

        private void OnOpenConfirm(string path)
        {
            var doc = CurrentDoc;
            if (string.IsNullOrWhiteSpace(path) || doc == null) return;

            path = NormalizePath(path.Trim());

            try
            {
                string resolvedPath = FileSystemManager.ResolvePath(path);
                if (!PermissionManager.CanRead(resolvedPath))
                {
                    SetStatus("Yetki isteniyor...");
                    Polkit.RequestAuthorization(
                        PermissionManager.GetRequiredReadAction(resolvedPath),
                        "Korumali bir dosyayi Not Defteri'nde acmak icin.",
                        granted =>
                        {
                            if (!AppManager.apps.Contains(this))
                                return;
                            if (granted)
                                OnOpenConfirm(resolvedPath);
                            else
                            {
                                SetStatus("Erisim reddedildi.");
                                Init.MarkSceneDirty();
                            }
                        });
                    return;
                }

                if (!FileSystemManager.FileExists(resolvedPath))
                {
                    SetStatus("Dosya bulunamadi!");
                    Init.MarkSceneDirty();
                    return;
                }

                string content = FileSystemManager.ReadFile(resolvedPath) ?? "";
                doc.Editor.Text = content;
                doc.Editor.CaretIndex = 0;
                doc.Editor.ClearSelection();
                doc.LastSavedText = content;
                doc.FilePath = resolvedPath;

                UpdateWindowTitle();
                SetStatus("Acildi: " + ExtractName(doc.FilePath));
                Init.MarkSceneDirty();
            }
            catch
            {
                SetStatus("Dosya acilirken hata olustu!");
                Init.MarkSceneDirty();
            }
        }

        public void SaveClick()
        {
            var doc = CurrentDoc;
            if (doc == null) return;

            if (string.IsNullOrEmpty(doc.FilePath))
            {
                SaveAsClick();
                return;
            }

            try
            {
                doc.FilePath = NormalizePath(FileSystemManager.ResolvePath(doc.FilePath));
                if (!PermissionManager.CanWrite(doc.FilePath))
                {
                    SetStatus("Yetki isteniyor...");
                    Polkit.RequestAuthorization(
                        PermissionManager.GetRequiredWriteAction(doc.FilePath),
                        "Korumali dosyayi kaydetmek icin.",
                        granted =>
                        {
                            if (!AppManager.apps.Contains(this))
                                return;
                            if (granted)
                                SaveClick();
                            else
                            {
                                SetStatus("Kaydetme yetkisi reddedildi.");
                                Init.MarkSceneDirty();
                            }
                        });
                    return;
                }

                string content = doc.Editor.Text ?? "";
                FileSystemManager.WriteFile(doc.FilePath, content);
                doc.LastSavedText = content;

                FileSystemManager.NotifyChanged();
                UpdateWindowTitle();
                SetStatus("Kaydedildi.");
                Init.MarkSceneDirty();
            }
            catch
            {
                SetStatus("Kaydetme hatasi!");
                Init.MarkSceneDirty();
            }
        }

        private void SaveAsClick()
        {
            string defaultPath = NormalizePath(UserManager.IsLoggedIn ? $"{UserManager.HomeDirectory}/not.txt" : "/home/not.txt");
            MessageBox msg = new MessageBox("Farkli Kaydet", "Dosya yolunu girin:", true, defaultPath, OnSaveAsConfirm, OnCancel);
            AppManager.Run(msg);
            Init.MarkSceneDirty();
        }

        private void OnSaveAsConfirm(string path)
        {
            var doc = CurrentDoc;
            if (string.IsNullOrWhiteSpace(path) || doc == null) return;

            path = NormalizePath(path.Trim());

            try
            {
                string resolvedTarget = NormalizePath(FileSystemManager.ResolvePath(path));
                if (!PermissionManager.CanWrite(resolvedTarget))
                {
                    SetStatus("Yetki isteniyor...");
                    Polkit.RequestAuthorization(
                        PermissionManager.GetRequiredWriteAction(resolvedTarget),
                        "Korumali konuma dosya kaydetmek icin.",
                        granted =>
                        {
                            if (!AppManager.apps.Contains(this))
                                return;
                            if (granted)
                                OnSaveAsConfirm(resolvedTarget);
                            else
                            {
                                SetStatus("Kaydetme yetkisi reddedildi.");
                                Init.MarkSceneDirty();
                            }
                        });
                    return;
                }

                doc.FilePath = resolvedTarget;
                string content = doc.Editor.Text ?? "";
                FileSystemManager.WriteFile(doc.FilePath, content);
                doc.LastSavedText = content;

                DesktopManager.RefreshIcons();
                UpdateWindowTitle();
                SetStatus("Kaydedildi: " + ExtractName(doc.FilePath));
                Init.MarkSceneDirty();
            }
            catch
            {
                doc.FilePath = null;
                SetStatus("Kaydetme hatasi!");
                Init.MarkSceneDirty();
            }
        }

        private void OnCancel()
        {
            SetStatus("Islem iptal edildi.");
            Init.MarkSceneDirty();
        }

        private void SetStatus(string msg)
        {
            if (_lblStatus != null)
                _lblStatus.Text = msg;
        }

        public void OpenFileDirectly(string path)
        {
            var doc = CurrentDoc;
            if (doc == null) return;

            try
            {
                string resolvedPath = NormalizePath(FileSystemManager.ResolvePath(path));
                if (!PermissionManager.CanRead(resolvedPath))
                {
                    SetStatus("Yetki isteniyor...");
                    Polkit.RequestAuthorization(
                        PermissionManager.GetRequiredReadAction(resolvedPath),
                        "Korumali bir dosyayi Not Defteri'nde acmak icin.",
                        granted =>
                        {
                            if (!AppManager.apps.Contains(this))
                                return;
                            if (granted)
                                OpenFileDirectly(resolvedPath);
                            else
                            {
                                SetStatus("Erisim reddedildi.");
                                Init.MarkSceneDirty();
                            }
                        });
                    return;
                }

                if (!FileSystemManager.FileExists(resolvedPath))
                {
                    SetStatus("Dosya bulunamadi: " + path);
                    Init.MarkSceneDirty();
                    return;
                }

                string content = FileSystemManager.ReadFile(resolvedPath) ?? "";
                doc.Editor.Text = content;
                doc.Editor.CaretIndex = 0;
                doc.Editor.ClearSelection();
                doc.LastSavedText = content;
                doc.FilePath = resolvedPath;

                UpdateWindowTitle();
                SetStatus("Acildi: " + ExtractName(doc.FilePath));
                Init.MarkSceneDirty();
            }
            catch
            {
                SetStatus("Dosya acilirken hata olustu!");
                Init.MarkSceneDirty();
            }
        }

        private string ExtractName(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return "";
            string path = NormalizePath(fullPath).TrimEnd('/');
            int index = path.LastIndexOf('/');
            return index >= 0 && index < path.Length - 1 ? path.Substring(index + 1) : path;
        }

        private string NormalizePath(string? path)
        {
            return string.IsNullOrEmpty(path) ? "" : path.Replace('\\', '/');
        }

        private void HandleTabCloseRequested(int index, TabPage page)
        {
            if (_tabs == null || index < 0 || index >= _docs.Count)
                return;

            if (_docs.Count <= 1)
            {
                _docs[0].Editor.Text = "";
                _docs[0].Editor.CaretIndex = 0;
                _docs[0].Editor.ClearSelection();
                _docs[0].FilePath = null;
                _docs[0].LastSavedText = "";
                _docs[0].Title = "Adsiz";
                page.Title = "Adsiz";
                UpdateWindowTitle();
                SetStatus("Son sekme temizlendi.");
                return;
            }

            _docs.RemoveAt(index);
            _tabs.RemoveTabAt(index);
            UpdateWindowTitle();
            SetStatus("Sekme kapatildi.");
        }

        public override bool OnKeyDown(KeyEvent keyEvent)
        {
            bool ctrlDown = KeyboardManager.ControlPressed || (keyEvent.Modifiers & ConsoleModifiers.Control) != 0;
            char lowerChar = char.ToLowerInvariant(keyEvent.KeyChar);

            bool isC = keyEvent.Key == Key.C || lowerChar == 'c' || keyEvent.KeyChar == '\x03';
            bool isX = keyEvent.Key == Key.X || lowerChar == 'x' || keyEvent.KeyChar == '\x18';
            bool isV = keyEvent.Key == Key.V || lowerChar == 'v' || keyEvent.KeyChar == '\x16';
            bool isA = keyEvent.Key == Key.A || lowerChar == 'a' || keyEvent.KeyChar == '\x01';
            bool isN = keyEvent.Key == Key.N || lowerChar == 'n' || keyEvent.KeyChar == '\x0E';
            bool isO = keyEvent.Key == Key.O || lowerChar == 'o' || keyEvent.KeyChar == '\x0F';
            bool isS = keyEvent.Key == Key.S || lowerChar == 's' || keyEvent.KeyChar == '\x13';

            if (ctrlDown || keyEvent.KeyChar == '\x03' || keyEvent.KeyChar == '\x18' ||
                keyEvent.KeyChar == '\x16' || keyEvent.KeyChar == '\x01' ||
                keyEvent.KeyChar == '\x0E' || keyEvent.KeyChar == '\x0F' || keyEvent.KeyChar == '\x13')
            {
                if (isC) { CopyClick(); return true; }
                if (isX) { CutClick(); return true; }
                if (isV) { PasteClick(); return true; }
                if (isA) { SelectAllClick(); return true; }
                if (isN) { NewClick(); return true; }
                if (isO) { OpenClick(); return true; }
                if (isS) { SaveClick(); return true; }
            }

            return false;
        }

        public override void Close()
        {
            _docs.Clear();
        }
    }
}