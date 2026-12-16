using System.Drawing;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Network;
using HolmiumOS.System;
using Cosmos.Kernel.System.FileSystem;

namespace HolmiumOS.GUI.Apps
{
    public class Settings : AppBase
    {
        private const int TabX = 12;
        private const int TabY = 12;
        private const int TabWidth = 700;
        private const int TabHeight = 456;
        private const int ContentWidth = TabWidth - TabControl.VerticalTabBarWidth;
        private const int W = 520;

        private TabControl? _tabs;
        private TabControl? _userTabs;
        private Label? _statusLabel;

        private Label? _homeUserLabel;
        private Label? _homePermLabel;
        private Label? _homeNetLabel;
        private Label? _homeKeyboardLabel;
        private Label? _homeWallpaperLabel;
        private Label? _homeStorageLabel;

        private ListBox? _usersListBox;
        private readonly List<string> _userNames = new List<string>();
        private string? _selectedUsername;
        private Label? _selectedUserLabel;
        private TextBox? _usernameInput;
        private TextBox? _passwordInput;
        private Label? _passwordHintLabel;
        private Label? _userStatusLabel;

        private Label? _permUserLabel;
        private Label? _permStatusLabel;
        private Label? _permFeedbackLabel;
        private Button? _elevateButton;
        private Button? _revokeButton;

        private ListBox? _keyboardListBox;
        private Label? _keyboardStatusLabel;
        private readonly (string Code, string Name)[] _keyboardLayouts =
        {
            ("tr", "Turkce Q (tr)"),
            ("us", "Ingilizce ABD (us)"),
            ("de", "Almanca (de)"),
            ("fr", "Fransizca (fr)"),
            ("gb", "Ingilizce BK (gb)"),
            ("es", "Ispanyolca (es)"),
            ("dvorak", "Dvorak (dvorak)")
        };

        private Label? _netStatusLabel;
        private Label? _netIpLabel;
        private Label? _netGatewayLabel;
        private TextBox? _dnsInput;
        private TextBox? _pingInput;
        private Label? _netFeedbackLabel;

        private ListBox? _volumeListBox;
        private Label? _storageDetailLabel;
        private Label? _storageBarLabel;
        private Label? _storageFeedbackLabel;
        private readonly List<(string Root, long Total, long Free, string Fs)> _volumes =
            new List<(string, long, long, string)>();

        private readonly (string Title, string Path)[] _wallpapers =
        {
            ("Varsayilan", Init.ResourcePath("Resources/Wallpaper.png")),
            ("Cosmos", Init.ResourcePath("Resources/WallpaperCosmos.png")),
            ("Holmium", Init.ResourcePath("Resources/WallpaperHolmium.png")),
            ("Gunbatimi", Init.ResourcePath("Resources/WallpaperSunset.png"))
        };

        public Settings() : base("Ayarlar")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Ayarlar";

            _tabs = new TabControl(TabX, TabY, TabWidth, TabHeight)
            {
                TabAlignment = TabAlignment.Vertical,
                SelectedIndexChanged = index =>
                    {
                        switch (index)
                        {
                            case 0: RefreshHomeTab(); break;
                            case 2: RefreshUsers(); RefreshPermissionsTab(); break;
                            case 4: RefreshNetworkTab(); break;
                            case 5: RefreshStorageTab(); break;
                        }
                        Init.MarkSceneDirty();
                    }
            };

            BuildHomeTab(_tabs.AddTab("Giris", showCloseButton: false));             // 0
            BuildWallpaperTab(_tabs.AddTab("Duvar Kagidi", showCloseButton: false)); // 1
            BuildUsersTab(_tabs.AddTab("Kullanicilar", showCloseButton: false));     // 2
            BuildKeyboardTab(_tabs.AddTab("Klavye", showCloseButton: false));        // 3
            BuildNetworkTab(_tabs.AddTab("Ag", showCloseButton: false));             // 4
            BuildStorageTab(_tabs.AddTab("Depolama", showCloseButton: false));       // 5

            _tabs.SelectedIndex = 0;
            _tabs.SyncTabVisibility();
            RefreshHomeTab();

            Window.AddControl(_tabs);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        // =====================================================================
        //  GIRIS (ANA SAYFA)
        // =====================================================================

        private void BuildHomeTab(TabPage page)
        {
            page.AddControl(new Label("HolmiumOS Ayarlar", 14, 14) { Width = W });
            page.AddControl(new Label("Sistem ozeti", 14, 40) { Width = W });

            _homeUserLabel = new Label("", 14, 74) { Width = W };
            _homePermLabel = new Label("", 14, 98) { Width = W };
            _homeNetLabel = new Label("", 14, 122) { Width = W };
            _homeKeyboardLabel = new Label("", 14, 146) { Width = W };
            _homeWallpaperLabel = new Label("", 14, 170) { Width = W };
            _homeStorageLabel = new Label("", 14, 194) { Width = W };

            page.AddControl(_homeUserLabel);
            page.AddControl(_homePermLabel);
            page.AddControl(_homeNetLabel);
            page.AddControl(_homeKeyboardLabel);
            page.AddControl(_homeWallpaperLabel);
            page.AddControl(_homeStorageLabel);

            RefreshHomeTab();
        }

        private void GoToTab(int index)
        {
            if (_tabs == null)
                return;
            _tabs.SelectedIndex = index;
            Init.MarkSceneDirty();
        }

        private void RefreshHomeTab()
        {
            if (_homeUserLabel == null || _homePermLabel == null || _homeNetLabel == null ||
                _homeKeyboardLabel == null || _homeWallpaperLabel == null || _homeStorageLabel == null)
                return;

            _homeUserLabel.Text = "Kullanici: " + (UserManager.IsLoggedIn ? UserManager.CurrentUser : "Oturum yok");

            if (UserManager.IsRoot)
                _homePermLabel.Text = "Yetki: Root (tam yetki)";
            else if (PermissionManager.IsElevated)
                _homePermLabel.Text = "Yetki: Yonetici yetkisi aktif";
            else
                _homePermLabel.Text = "Yetki: Standart kullanici";

            _homeNetLabel.Text = "Ag: " + (NetworkManager.IsConnected
                ? "Bagli (" + NetworkManager.LocalIp + ")"
                : "Bagli degil");

            _homeKeyboardLabel.Text = "Klavye duzeni: " + UserConfig.CurrentKeyboardLayout;

            string wp = Init.CurrentWallpaperPath;
            _homeWallpaperLabel.Text = "Duvar kagidi: " + (string.IsNullOrEmpty(wp) ? "Duz renk" : Path.GetFileName(wp));

            if (_volumes.Count > 0)
            {
                var v = _volumes[0];
                long used = Math.Max(0, v.Total - v.Free);
                int percent = v.Total > 0 ? (int)(used * 100 / v.Total) : 0;
                _homeStorageLabel.Text = $"Depolama ({v.Root}): {FormatSize(used)} / {FormatSize(v.Total)}  (%{percent})";
            }
            else
            {
                _homeStorageLabel.Text = "Depolama: bilgi yok";
            }
        }


        private void BuildUsersTab(TabPage page)
        {
            _userTabs = new TabControl(0, 0, ContentWidth, TabHeight)
            {
                SelectedIndexChanged = index =>
                {
                    if (index == 0) RefreshUsers();
                    else RefreshPermissionsTab();
                    Init.MarkSceneDirty();
                }
            };

            BuildAccountsPage(_userTabs.AddTab("Hesaplar", showCloseButton: false));
            BuildPermissionsTab(_userTabs.AddTab("Izinler", showCloseButton: false));

            _userTabs.SelectedIndex = 0;
            _userTabs.SyncTabVisibility();
            page.AddControl(_userTabs);
        }

        private void BuildAccountsPage(TabPage page)
        {
            page.AddControl(new Label("Kayitli kullanicilar:", 14, 12));

            _usersListBox = new ListBox(14, 36, W, 120)
            {
                OnSelectedIndexChanged = (index, _) => OnUserSelected(index)
            };
            page.AddControl(_usersListBox);

            _selectedUserLabel = new Label("Secim yok (yeni kullanici ekleyebilirsiniz)", 14, 166) { Width = W };
            page.AddControl(_selectedUserLabel);

            page.AddControl(new Label("Kullanici adi:", 14, 192));
            _usernameInput = new TextBox(14, 214, 252, 36) { MaxLength = 32 };
            page.AddControl(_usernameInput);

            page.AddControl(new Label("Parola:", 282, 192));
            _passwordInput = new TextBox(282, 214, 252, 36)
            {
                MaxLength = 64,
                PasswordMode = true
            };
            page.AddControl(_passwordInput);

            _passwordHintLabel = new Label("Yeni hesap icin parola zorunludur.", 14, 258) { Width = W };
            page.AddControl(_passwordHintLabel);

            page.AddControl(new Button("Ekle", 14, 286, 120, 36) { ClickAction = AddUser });
            page.AddControl(new Button("Duzenle", 146, 286, 120, 36) { ClickAction = EditSelectedUser });
            page.AddControl(new Button("Sil", 278, 286, 120, 36) { ClickAction = DeleteSelectedUser });
            page.AddControl(new Button("Temizle", 410, 286, 124, 36) { ClickAction = ClearUserForm });

            _userStatusLabel = new Label("", 14, 334) { Width = W };
            page.AddControl(_userStatusLabel);

            RefreshUsers();
        }

        private void BuildPermissionsTab(TabPage page)
        {
            page.AddControl(new Label("Oturum ve Yetki Yonetimi", 14, 14));

            _permUserLabel = new Label("", 14, 46) { Width = W };
            _permStatusLabel = new Label("", 14, 74) { Width = W };
            page.AddControl(_permUserLabel);
            page.AddControl(_permStatusLabel);

            page.AddControl(new Label("Standart kullanicilar yalnizca kendi ev klasoru ve /mnt/tmp icinde", 14, 112) { Width = W });
            page.AddControl(new Label("degisiklik yapabilir. Sistem ve kullanici islemleri root parolasi ister.", 14, 134) { Width = W });
            page.AddControl(new Label("Yetki alindiginda root dogrulamasi 2 dakika boyunca gecerli kalir.", 14, 156) { Width = W });

            _elevateButton = new Button("Yonetici Yetkisi Al", 14, 196, 200, 38)
            {
                ClickAction = RequestElevation
            };
            _revokeButton = new Button("Yetkiyi Birak", 226, 196, 160, 38)
            {
                ClickAction = RevokeElevation
            };
            var refreshBtn = new Button("Yenile", 398, 196, 136, 38)
            {
                ClickAction = () =>
                {
                    RefreshPermissionsTab();
                    Init.MarkSceneDirty();
                }
            };

            page.AddControl(_elevateButton);
            page.AddControl(_revokeButton);
            page.AddControl(refreshBtn);

            _permFeedbackLabel = new Label("", 14, 250) { Width = W };
            page.AddControl(_permFeedbackLabel);

            RefreshPermissionsTab();
        }

        private void RefreshPermissionsTab()
        {
            if (_permUserLabel == null || _permStatusLabel == null || _elevateButton == null || _revokeButton == null)
                return;

            string currentUser = UserManager.IsLoggedIn ? UserManager.CurrentUser : "Oturum yok";
            _permUserLabel.Text = "Aktif kullanici: " + currentUser;

            if (UserManager.IsRoot)
            {
                _permStatusLabel.Text = "Yetki seviyesi: Root (Tam sistem yetkisi)";
                _elevateButton.Visible = false;
                _revokeButton.Visible = false;
            }
            else if (PermissionManager.IsElevated)
            {
                int remaining = Polkit.GetRemainingSeconds();
                _permStatusLabel.Text = remaining > 0
                    ? $"Yetki seviyesi: Yonetici Yetkisi Aktif (kalan: {remaining} sn)"
                    : "Yetki seviyesi: Yonetici Yetkisi Aktif";
                _elevateButton.Visible = false;
                _revokeButton.Visible = true;
            }
            else
            {
                _permStatusLabel.Text = "Yetki seviyesi: Standart Kullanici";
                _elevateButton.Visible = true;
                _revokeButton.Visible = false;
            }
        }

        private void RequestElevation()
        {
            if (UserManager.IsRoot)
            {
                if (_permFeedbackLabel != null)
                    _permFeedbackLabel.Text = "Root hesabi zaten tam yetkiye sahiptir.";
                RefreshPermissionsTab();
                Init.MarkSceneDirty();
                return;
            }

            Polkit.RequestAuthorization(
                PolkitActions.Administrator,
                "Yonetici yetkisi almak icin root parolasi gerekiyor.",
                granted =>
                {
                    if (!AppManager.apps.Contains(this))
                        return;

                    if (_permFeedbackLabel != null)
                    {
                        _permFeedbackLabel.Text = granted
                            ? "Yonetici yetkisi aktif edildi."
                            : "Yetkilendirme iptal edildi veya reddedildi.";
                    }

                    RefreshPermissionsTab();
                    Init.MarkSceneDirty();
                });
        }

        private void RevokeElevation()
        {
            Polkit.ClearAuthorizations();
            if (_permFeedbackLabel != null)
                _permFeedbackLabel.Text = "Yonetici yetkisi birakildi. Standart moda donuldu.";
            RefreshPermissionsTab();
            Init.MarkSceneDirty();
        }

        private void OnUserSelected(int index)
        {
            if (index < 0 || index >= _userNames.Count)
                return;

            _selectedUsername = _userNames[index];
            if (_usernameInput != null)
                _usernameInput.Text = _selectedUsername;
            if (_passwordInput != null)
                _passwordInput.Text = "";

            if (_selectedUserLabel != null)
                _selectedUserLabel.Text = "Secili kullanici: " + _selectedUsername;

            if (_passwordHintLabel != null)
            {
                _passwordHintLabel.Text = _selectedUsername.Equals("root", StringComparison.OrdinalIgnoreCase)
                    ? "Root adi degistirilemez; yalnizca yeni parola belirlenebilir."
                    : "Duzenlemede parolayi bos birakirsaniz mevcut parola korunur.";
            }

            if (_userStatusLabel != null)
                _userStatusLabel.Text = "";

            Init.MarkSceneDirty();
        }

        private void ClearUserForm()
        {
            _selectedUsername = null;
            if (_usersListBox != null)
                _usersListBox.SelectIndex(-1);
            if (_usernameInput != null)
                _usernameInput.Text = "";
            if (_passwordInput != null)
                _passwordInput.Text = "";
            if (_selectedUserLabel != null)
                _selectedUserLabel.Text = "Secim yok (yeni kullanici ekleyebilirsiniz)";
            if (_passwordHintLabel != null)
                _passwordHintLabel.Text = "Yeni hesap icin parola zorunludur.";
            if (_userStatusLabel != null)
                _userStatusLabel.Text = "";
            Init.MarkSceneDirty();
        }

        private void AddUser()
        {
            if (_usernameInput == null || _passwordInput == null || _userStatusLabel == null)
                return;

            string username = _usernameInput.Text.Trim().ToLowerInvariant();
            string password = _passwordInput.Text;

            if (!UserManager.IsValidUsername(username, out string validationError))
            {
                _userStatusLabel.Text = validationError;
                Init.MarkSceneDirty();
                return;
            }

            if (string.IsNullOrEmpty(password))
            {
                _userStatusLabel.Text = "Parola bos olamaz.";
                Init.MarkSceneDirty();
                return;
            }

            if (UserManager.UserExists(username))
            {
                _userStatusLabel.Text = "Bu kullanici zaten mevcut. Degistirmek icin Duzenle'ye basin.";
                Init.MarkSceneDirty();
                return;
            }

            Polkit.RequestAuthorization(
                PolkitActions.ManageUsers,
                "Yeni kullanici hesabi eklemek icin yonetici yetkisi gerekiyor.",
                authorized =>
                {
                    if (!AppManager.apps.Contains(this))
                        return;

                    if (!authorized)
                    {
                        _userStatusLabel.Text = "Yetkilendirme reddedildi.";
                    }
                    else
                    {
                        try
                        {
                            if (UserManager.CreateUser(username, password))
                            {
                                ClearUserForm();
                                RefreshUsers();
                                SelectUserInList(username);
                                _userStatusLabel.Text = username + " kullanicisi eklendi.";
                                NotificationManager.Add("Ayarlar", username + " kullanicisi eklendi.", NotificationType.Success, 4);
                            }
                            else
                            {
                                _userStatusLabel.Text = "Kullanici eklenemedi. Yetkinizi ve bilgileri kontrol edin.";
                            }
                        }
                        catch (IOException)
                        {
                            _userStatusLabel.Text = "Kullanici dosyalari yazilamadi.";
                        }
                        catch (UnauthorizedAccessException)
                        {
                            _userStatusLabel.Text = "Kullanici dosyalarina erisim reddedildi.";
                        }
                    }

                    RefreshPermissionsTab();
                    Init.MarkSceneDirty();
                });
        }

        private void EditSelectedUser()
        {
            if (_usernameInput == null || _passwordInput == null || _userStatusLabel == null)
                return;

            if (string.IsNullOrEmpty(_selectedUsername))
            {
                _userStatusLabel.Text = "Lutfen listeden duzenlenecek bir kullanici secin.";
                Init.MarkSceneDirty();
                return;
            }

            string targetUser = _selectedUsername;
            string newUsername = _usernameInput.Text.Trim().ToLowerInvariant();
            string newPassword = _passwordInput.Text;

            bool renaming = !newUsername.Equals(targetUser, StringComparison.OrdinalIgnoreCase);
            bool changingPassword = !string.IsNullOrEmpty(newPassword);

            if (!renaming && !changingPassword)
            {
                _userStatusLabel.Text = "Degisiklik yapmak icin yeni ad veya yeni parola girin.";
                Init.MarkSceneDirty();
                return;
            }

            if (renaming)
            {
                if (targetUser.Equals("root", StringComparison.OrdinalIgnoreCase))
                {
                    _userStatusLabel.Text = "Root kullanicisinin adi degistirilemez.";
                    Init.MarkSceneDirty();
                    return;
                }

                if (!UserManager.IsValidUsername(newUsername, out string validationError))
                {
                    _userStatusLabel.Text = validationError;
                    Init.MarkSceneDirty();
                    return;
                }

                if (UserManager.UserExists(newUsername))
                {
                    _userStatusLabel.Text = "Bu kullanici adi zaten kullaniliyor.";
                    Init.MarkSceneDirty();
                    return;
                }
            }

            bool requiresAdmin = renaming ||
                !targetUser.Equals(UserManager.CurrentUser, StringComparison.OrdinalIgnoreCase);

            if (requiresAdmin)
            {
                Polkit.RequestAuthorization(
                    PolkitActions.ManageUsers,
                    $"'{targetUser}' kullanicisini duzenlemek icin yonetici yetkisi gerekiyor.",
                    authorized =>
                    {
                        if (!AppManager.apps.Contains(this))
                            return;

                        if (!authorized)
                        {
                            _userStatusLabel.Text = "Yetkilendirme reddedildi.";
                            Init.MarkSceneDirty();
                            return;
                        }

                        ApplyUserEdit(targetUser, newUsername, newPassword, renaming, changingPassword);
                    });
            }
            else
            {
                ApplyUserEdit(targetUser, newUsername, newPassword, renaming, changingPassword);
            }
        }

        private void ApplyUserEdit(string targetUser, string newUsername, string newPassword, bool renaming, bool changingPassword)
        {
            if (_userStatusLabel == null || _passwordInput == null)
                return;

            try
            {
                string finalUsername = targetUser;
                if (renaming)
                {
                    if (!UserManager.RenameUser(targetUser, newUsername))
                    {
                        _userStatusLabel.Text = "Kullanici adi degistirilemedi.";
                        Init.MarkSceneDirty();
                        return;
                    }
                    finalUsername = newUsername;
                }

                if (changingPassword)
                {
                    if (!UserManager.ChangePassword(finalUsername, newPassword))
                    {
                        _userStatusLabel.Text = renaming
                            ? "Ad degistirildi ancak parola guncellenemedi."
                            : "Parola guncellenemedi.";
                        RefreshUsers();
                        SelectUserInList(finalUsername);
                        Init.MarkSceneDirty();
                        return;
                    }
                }

                _passwordInput.Text = "";
                RefreshUsers();
                SelectUserInList(finalUsername);
                RefreshPermissionsTab();
                _userStatusLabel.Text = finalUsername + " kullanicisi guncellendi.";
                NotificationManager.Add("Ayarlar", finalUsername + " hesabi guncellendi.", NotificationType.Success, 4);
            }
            catch (IOException)
            {
                _userStatusLabel.Text = "Kullanici dosyalari yazilamadi.";
            }
            catch (UnauthorizedAccessException)
            {
                _userStatusLabel.Text = "Kullanici dosyalarina erisim reddedildi.";
            }

            Init.MarkSceneDirty();
        }

        private void DeleteSelectedUser()
        {
            if (_userStatusLabel == null)
                return;

            if (string.IsNullOrEmpty(_selectedUsername))
            {
                _userStatusLabel.Text = "Lutfen listeden silinecek bir kullanici secin.";
                Init.MarkSceneDirty();
                return;
            }

            string targetUser = _selectedUsername;
            if (targetUser.Equals("root", StringComparison.OrdinalIgnoreCase))
            {
                _userStatusLabel.Text = "Root hesabi silinemez.";
                Init.MarkSceneDirty();
                return;
            }

            bool deletingSelf = targetUser.Equals(UserManager.CurrentUser, StringComparison.OrdinalIgnoreCase);
            string prompt = deletingSelf
                ? $"Aktif kullanici '{targetUser}' silinsin mi? Oturum kapatilacaktir."
                : $"'{targetUser}' kullanicisi ve ev klasoru silinsin mi?";

            AppManager.Run(new MessageBox(
                title: "Kullaniciyi Sil",
                message: prompt,
                showInput: false,
                confirmBtnText: "Sil",
                cancelBtnText: "Iptal",
                onConfirm: _ =>
                {
                    Polkit.RequestAuthorization(
                        PolkitActions.ManageUsers,
                        $"'{targetUser}' kullanicisini silmek icin yonetici yetkisi gerekiyor.",
                        authorized =>
                        {
                            if (!authorized)
                            {
                                if (AppManager.apps.Contains(this))
                                {
                                    _userStatusLabel.Text = "Yetkilendirme reddedildi.";
                                    Init.MarkSceneDirty();
                                }
                                return;
                            }

                            try
                            {
                                if (UserManager.DeleteUser(targetUser))
                                {
                                    if (!UserManager.IsLoggedIn)
                                    {
                                        WindowManager.CloseAll();
                                        Init.MarkSceneDirty();
                                        return;
                                    }

                                    if (AppManager.apps.Contains(this))
                                    {
                                        ClearUserForm();
                                        RefreshUsers();
                                        RefreshPermissionsTab();
                                        _userStatusLabel.Text = targetUser + " kullanicisi silindi.";
                                    }
                                    NotificationManager.Add("Ayarlar", targetUser + " kullanicisi silindi.", NotificationType.Success, 4);
                                }
                                else if (AppManager.apps.Contains(this))
                                {
                                    _userStatusLabel.Text = "Kullanici silinemedi.";
                                }
                            }
                            catch (IOException)
                            {
                                if (AppManager.apps.Contains(this))
                                    _userStatusLabel.Text = "Kullanici dosyalari guncellenemedi.";
                            }
                            catch (UnauthorizedAccessException)
                            {
                                if (AppManager.apps.Contains(this))
                                    _userStatusLabel.Text = "Kullanici dosyalarina erisim reddedildi.";
                            }

                            Init.MarkSceneDirty();
                        });
                }));
        }

        private void RefreshUsers()
        {
            if (_usersListBox == null)
                return;

            _usersListBox.Clear();
            _userNames.Clear();

            foreach (string username in UserManager.GetUsers())
            {
                _userNames.Add(username);

                bool isRoot = username.Equals("root", StringComparison.OrdinalIgnoreCase);
                bool isCurrent = username.Equals(UserManager.CurrentUser, StringComparison.OrdinalIgnoreCase);

                string label = username;
                if (isRoot && isCurrent)
                    label += "  (Yonetici, Aktif)";
                else if (isRoot)
                    label += "  (Yonetici)";
                else if (isCurrent)
                    label += "  (Aktif)";

                _usersListBox.AddItem(label);
            }

            if (!string.IsNullOrEmpty(_selectedUsername))
                SelectUserInList(_selectedUsername);
        }

        private void SelectUserInList(string username)
        {
            if (_usersListBox == null)
                return;

            for (int i = 0; i < _userNames.Count; i++)
            {
                if (_userNames[i].Equals(username, StringComparison.OrdinalIgnoreCase))
                {
                    _usersListBox.SelectIndex(i);
                    OnUserSelected(i);
                    return;
                }
            }
        }


        private void BuildWallpaperTab(TabPage page)
        {
            page.AddControl(new Label("Duvar Kagitlari:", 14, 12));

            int cardW = 258;
            int picH = 88;
            int btnH = 28;
            int colGap = 20;
            int rowGap = 14;
            int startX = 14;
            int startY = 36;

            for (int i = 0; i < _wallpapers.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;

                int x = startX + col * (cardW + colGap);
                int y = startY + row * (picH + btnH + 6 + rowGap);

                string title = _wallpapers[i].Title;
                string path = _wallpapers[i].Path;

                var pic = new PictureBox(x, y, cardW, picH)
                {
                    SizeMode = PictureBoxSizeMode.Zoom
                };
                pic.LoadFromFile(path);
                page.AddControl(pic);

                var applyBtn = new Button($"{title} Uygula", x, y + picH + 4, cardW, btnH)
                {
                    ClickAction = () =>
                    {
                        if (Init.SetWallpaper(path))
                        {
                            UserConfig.SaveWallpaper(path);
                            SetStatusFileName(path);
                            Init.MarkSceneDirty();
                            NotificationManager.Add("Ayarlar", Path.GetFileName(path) + " uygulandi.", NotificationType.Success, 3);
                        }
                        else
                        {
                            NotificationManager.Add("Hata", "Yuklenemedi: " + Path.GetFileName(path), NotificationType.Error, 4);
                        }
                    }
                };
                page.AddControl(applyBtn);
            }

            int colorSectionY = startY + 2 * (picH + btnH + 6 + rowGap) + 4;
            page.AddControl(new Label("Duz Renk Temalar:", 14, colorSectionY));

            int colorBtnY = colorSectionY + 24;
            AddColorButton(page, "Koyu Gri", Color.FromArgb(20, 20, 24), 14, colorBtnY);
            AddColorButton(page, "Gece Mavisi", Color.FromArgb(18, 28, 48), 194, colorBtnY);
            AddColorButton(page, "Zumrut", Color.FromArgb(16, 44, 42), 374, colorBtnY);

            _statusLabel = new Label("", 14, colorBtnY + 42) { Width = W };
            SetStatusFileName(Init.CurrentWallpaperPath);
            page.AddControl(_statusLabel);
        }

        private void AddColorButton(TabPage page, string title, Color color, int x, int y)
        {
            var btn = new Button(title, x, y, 172, 30)
            {
                ClickAction = () =>
                {
                    Init.SetDesktopBackground(color);
                    UserConfig.SaveBackgroundColor(color);
                    if (_statusLabel != null)
                        _statusLabel.Text = "Aktif: " + title;
                    Init.MarkSceneDirty();
                    NotificationManager.Add("Ayarlar", title + " arka plan uygulandi.", NotificationType.Info, 3);
                }
            };
            page.AddControl(btn);
        }

        private void SetStatusFileName(string path)
        {
            if (_statusLabel == null)
                return;

            string fileName = string.IsNullOrEmpty(path) ? "Yok" : Path.GetFileName(path);
            _statusLabel.Text = "Aktif: " + fileName;
        }


        private void BuildKeyboardTab(TabPage page)
        {
            page.AddControl(new Label("Klavye Duzeni Secimi (.config/keyboard-layout):", 14, 14) { Width = W });

            _keyboardListBox = new ListBox(14, 44, W, 220);
            int activeIndex = 0;
            for (int i = 0; i < _keyboardLayouts.Length; i++)
            {
                _keyboardListBox.AddItem(_keyboardLayouts[i].Name);
                if (_keyboardLayouts[i].Code.Equals(UserConfig.CurrentKeyboardLayout, StringComparison.OrdinalIgnoreCase))
                    activeIndex = i;
            }
            _keyboardListBox.SelectIndex(activeIndex);
            page.AddControl(_keyboardListBox);

            page.AddControl(new Button("Klavye Duzenini Uygula", 14, 280, 220, 38)
            {
                ClickAction = ApplySelectedKeyboardLayout
            });

            _keyboardStatusLabel = new Label("Aktif duzen: " + UserConfig.CurrentKeyboardLayout, 14, 332) { Width = W };
            page.AddControl(_keyboardStatusLabel);
        }

        private void ApplySelectedKeyboardLayout()
        {
            if (_keyboardListBox == null || _keyboardStatusLabel == null)
                return;

            int idx = _keyboardListBox.SelectedIndex;
            if (idx < 0 || idx >= _keyboardLayouts.Length)
                return;

            var selected = _keyboardLayouts[idx];
            if (UserConfig.ApplyKeyboardLayout(selected.Code, save: true))
            {
                _keyboardStatusLabel.Text = "Aktif duzen kaydedildi: " + selected.Name;
                NotificationManager.Add("Klavye", selected.Name + " uygulandi.", NotificationType.Success, 3);
            }
            else
            {
                _keyboardStatusLabel.Text = "Klavye duzeni uygulanamadi.";
            }
            Init.MarkSceneDirty();
        }


        private void BuildNetworkTab(TabPage page)
        {
            page.AddControl(new Label("Ag Baglantisi ve DNS Ayarlari", 14, 14) { Width = W });

            _netStatusLabel = new Label("", 14, 44) { Width = W };
            _netIpLabel = new Label("", 14, 70) { Width = W };
            _netGatewayLabel = new Label("", 14, 96) { Width = W };
            page.AddControl(_netStatusLabel);
            page.AddControl(_netIpLabel);
            page.AddControl(_netGatewayLabel);

            page.AddControl(new Label("DNS Sunucusu:", 14, 132));
            _dnsInput = new TextBox(14, 156, 252, 36) { Text = NetworkManager.DnsServerIp, MaxLength = 45 };
            page.AddControl(_dnsInput);

            page.AddControl(new Button("DNS Kaydet", 278, 156, 120, 36) { ClickAction = SaveDns });
            page.AddControl(new Button("DHCP Yenile", 410, 156, 124, 36) { ClickAction = RenewDhcp });

            page.AddControl(new Label("Ping Testi (IP veya Alan Adi):", 14, 210));
            _pingInput = new TextBox(14, 234, 384, 36) { Text = "1.1.1.1", MaxLength = 64 };
            page.AddControl(_pingInput);

            page.AddControl(new Button("Ping At", 410, 234, 124, 36) { ClickAction = RunPingTest });

            _netFeedbackLabel = new Label("", 14, 286) { Width = W };
            page.AddControl(_netFeedbackLabel);

            RefreshNetworkTab();
        }

        private void RefreshNetworkTab()
        {
            if (_netStatusLabel == null || _netIpLabel == null || _netGatewayLabel == null)
                return;

            _netStatusLabel.Text = "Durum: " + (NetworkManager.IsConnected ? "Bagli" : "Bagli Degil");
            _netIpLabel.Text = "Yerel IP: " + NetworkManager.LocalIp;
            _netGatewayLabel.Text = "Ag Gecidi: " + NetworkManager.GatewayIp;
        }

        private void SaveDns()
        {
            if (_dnsInput == null || _netFeedbackLabel == null)
                return;

            _netFeedbackLabel.Text = NetworkManager.SetDns(_dnsInput.Text)
                ? "DNS guncellendi: " + NetworkManager.DnsServerIp
                : "Gecersiz DNS adresi.";
            Init.MarkSceneDirty();
        }

        private void RenewDhcp()
        {
            NetworkManager.Init();
            RefreshNetworkTab();
            if (_netFeedbackLabel != null)
                _netFeedbackLabel.Text = NetworkManager.IsConnected ? "DHCP yenilendi." : "DHCP basarisiz.";
            Init.MarkSceneDirty();
        }

        private void RunPingTest()
        {
            if (_pingInput == null || _netFeedbackLabel == null)
                return;

            int ms = NetworkManager.PingHost(_pingInput.Text.Trim(), 3000);
            _netFeedbackLabel.Text = ms >= 0
                ? $"Ping basarili: {ms} ms"
                : "Ping zaman asimi veya cozumleme hatasi.";
            Init.MarkSceneDirty();
        }


        private void BuildStorageTab(TabPage page)
        {
            page.AddControl(new Label("Depolama Birimleri (Cosmos VFS)", 14, 14) { Width = W });

            _volumeListBox = new ListBox(14, 44, W, 130)
            {
                OnSelectedIndexChanged = (index, _) =>
                {
                    UpdateStorageDetail(index);
                    Init.MarkSceneDirty();
                }
            };
            page.AddControl(_volumeListBox);

            _storageDetailLabel = new Label("", 14, 188) { Width = W };
            page.AddControl(_storageDetailLabel);

            _storageBarLabel = new Label("", 14, 216) { Width = W };
            page.AddControl(_storageBarLabel);

            page.AddControl(new Button("Yenile", 14, 256, 120, 36)
            {
                ClickAction = () =>
                {
                    RefreshStorageTab();
                    Init.MarkSceneDirty();
                }
            });

            _storageFeedbackLabel = new Label("", 14, 304) { Width = W };
            page.AddControl(_storageFeedbackLabel);

            RefreshStorageTab();
        }

        private void RefreshStorageTab()
        {
            if (_volumeListBox == null || _storageFeedbackLabel == null)
                return;

            _volumeListBox.Clear();
            _volumes.Clear();
            _storageFeedbackLabel.Text = "";

            try
            {
                foreach (VfsMount m in VfsManager.Mounts)
                {
                    string root = m.MountPoint;
                    long total = 0, free = 0;
                    string fs = m.Name;

                    if (VfsManager.TryStatFs(root, out VfsStatFs stats))
                    {
                        total = (long)(stats.Blocks * stats.BlockSize);
                        free = (long)(stats.AvailableBlocks * stats.BlockSize);
                    }

                    _volumes.Add((root, total, free, fs));
                    string ro = m.IsReadOnly ? " (salt okunur)" : "";
                    _volumeListBox.AddItem($"{root}   {FormatSize(total)}   [{fs}]{ro}");
                }
            }
            catch (Exception)
            {
                _storageFeedbackLabel.Text = "Depolama birimleri okunamadi.";
            }

            if (_volumes.Count == 0)
            {
                if (string.IsNullOrEmpty(_storageFeedbackLabel.Text))
                    _storageFeedbackLabel.Text = "Bagli depolama birimi bulunamadi.";
                if (_storageDetailLabel != null) _storageDetailLabel.Text = "";
                if (_storageBarLabel != null) _storageBarLabel.Text = "";
                return;
            }

            _volumeListBox.SelectIndex(0);
            UpdateStorageDetail(0);
        }

        private void UpdateStorageDetail(int index)
        {
            if (_storageDetailLabel == null || _storageBarLabel == null)
                return;

            if (index < 0 || index >= _volumes.Count)
            {
                _storageDetailLabel.Text = "";
                _storageBarLabel.Text = "";
                return;
            }

            var v = _volumes[index];
            long used = Math.Max(0, v.Total - v.Free);
            int percent = v.Total > 0 ? (int)(used * 100 / v.Total) : 0;

            _storageDetailLabel.Text =
                $"{v.Root}  Toplam: {FormatSize(v.Total)}  Kullanilan: {FormatSize(used)}  Bos: {FormatSize(v.Free)}";

            const int barLen = 40;
            int filled = Math.Clamp(percent * barLen / 100, 0, barLen);
            _storageBarLabel.Text = "[" + new string('#', filled) + new string('-', barLen - filled) + "] %" + percent;
        }

        private static string FormatSize(long bytes)
        {
            if (bytes <= 0) return "0 B";
            const long KB = 1024, MB = KB * 1024, GB = MB * 1024;
            if (bytes >= GB) return (bytes / GB) + "." + ((bytes % GB) * 10 / GB) + " GB";
            if (bytes >= MB) return (bytes / MB) + "." + ((bytes % MB) * 10 / MB) + " MB";
            if (bytes >= KB) return (bytes / KB) + " KB";
            return bytes + " B";
        }
    }
}