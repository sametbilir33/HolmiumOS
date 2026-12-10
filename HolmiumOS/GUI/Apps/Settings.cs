using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Network;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
    public class Settings : AppBase
    {
        private const int TabX = 12;
        private const int TabY = 12;
        private const int TabWidth = 520;
        private const int TabHeight = 456;

        private TabControl? _tabs;
        private Label? _statusLabel;

        // Kullanicilar sekmesi
        private ListBox? _usersListBox;
        private readonly List<string> _userNames = new List<string>();
        private string? _selectedUsername;
        private Label? _selectedUserLabel;
        private TextBox? _usernameInput;
        private TextBox? _passwordInput;
        private Label? _passwordHintLabel;
        private Label? _userStatusLabel;

        // Yetkiler sekmesi
        private Label? _permUserLabel;
        private Label? _permStatusLabel;
        private Label? _permFeedbackLabel;
        private Button? _elevateButton;
        private Button? _revokeButton;

        // Klavye sekmesi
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

        // Ag sekmesi
        private Label? _netStatusLabel;
        private Label? _netIpLabel;
        private Label? _netGatewayLabel;
        private TextBox? _dnsInput;
        private TextBox? _pingInput;
        private Label? _netFeedbackLabel;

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

            _tabs = new TabControl(TabX, TabY, TabWidth, TabHeight);
            _tabs.SelectedIndexChanged = index =>
            {
                if (index == 1)
                    RefreshUsers();
                else if (index == 2)
                    RefreshPermissionsTab();
                else if (index == 4)
                    RefreshNetworkTab();
                Init.MarkSceneDirty();
            };

            BuildWallpaperTab(_tabs.AddTab("Duvar Kagidi", showCloseButton: false));
            BuildUsersTab(_tabs.AddTab("Kullanicilar", showCloseButton: false));
            BuildPermissionsTab(_tabs.AddTab("Yetkiler", showCloseButton: false));
            BuildKeyboardTab(_tabs.AddTab("Klavye", showCloseButton: false));
            BuildNetworkTab(_tabs.AddTab("Ag", showCloseButton: false));

            _tabs.SelectedIndex = 0;
            _tabs.SyncTabVisibility();

            Window.AddControl(_tabs);
            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void BuildUsersTab(TabPage page)
        {
            page.AddControl(new Label("Kayitli kullanicilar:", 14, 12));

            _usersListBox = new ListBox(14, 36, 492, 132);
            _usersListBox.OnSelectedIndexChanged = (index, _) => OnUserSelected(index);
            page.AddControl(_usersListBox);

            _selectedUserLabel = new Label("Secim yok (yeni kullanici ekleyebilirsiniz)", 14, 178) { Width = 492 };
            page.AddControl(_selectedUserLabel);

            page.AddControl(new Label("Kullanici adi:", 14, 204));
            _usernameInput = new TextBox(14, 226, 238, 36) { MaxLength = 32 };
            page.AddControl(_usernameInput);

            page.AddControl(new Label("Parola:", 268, 204));
            _passwordInput = new TextBox(268, 226, 238, 36)
            {
                MaxLength = 64,
                PasswordMode = true
            };
            page.AddControl(_passwordInput);

            _passwordHintLabel = new Label("Yeni hesap icin parola zorunludur.", 14, 270) { Width = 492 };
            page.AddControl(_passwordHintLabel);

            var addButton = new Button("Ekle", 14, 298, 114, 36) { ClickAction = AddUser };
            var editButton = new Button("Duzenle", 140, 298, 114, 36) { ClickAction = EditSelectedUser };
            var deleteButton = new Button("Sil", 266, 298, 114, 36) { ClickAction = DeleteSelectedUser };
            var clearButton = new Button("Temizle", 392, 298, 114, 36) { ClickAction = ClearUserForm };

            page.AddControl(addButton);
            page.AddControl(editButton);
            page.AddControl(deleteButton);
            page.AddControl(clearButton);

            _userStatusLabel = new Label("", 14, 346) { Width = 492 };
            page.AddControl(_userStatusLabel);

            RefreshUsers();
        }

        private void BuildPermissionsTab(TabPage page)
        {
            page.AddControl(new Label("Oturum ve Yetki Yonetimi", 14, 14));

            _permUserLabel = new Label("", 14, 46) { Width = 492 };
            _permStatusLabel = new Label("", 14, 74) { Width = 492 };
            page.AddControl(_permUserLabel);
            page.AddControl(_permStatusLabel);

            page.AddControl(new Label("Standart kullanicilar yalnizca kendi ev klasoru ve /mnt/tmp icinde", 14, 112) { Width = 492 });
            page.AddControl(new Label("degisiklik yapabilir. Sistem ve kullanici islemleri root parolasi ister.", 14, 134) { Width = 492 });
            page.AddControl(new Label("Yetki alindiginda root dogrulamasi 2 dakika boyunca gecerli kalir.", 14, 156) { Width = 492 });

            _elevateButton = new Button("Yonetici Yetkisi Al", 14, 196, 200, 38)
            {
                ClickAction = RequestElevation
            };
            _revokeButton = new Button("Yetkiyi Birak", 226, 196, 160, 38)
            {
                ClickAction = RevokeElevation
            };
            var refreshBtn = new Button("Yenile", 398, 196, 108, 38)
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

            _permFeedbackLabel = new Label("", 14, 250) { Width = 492 };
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
                                _userStatusLabel.Text = username + " kullanicisi eklendi.";
                                ClearUserForm();
                                RefreshUsers();
                                SelectUserInList(username);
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

            int cardW = 236;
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

                var pic = new PictureBox(x, y, cardW, picH);
                pic.SizeMode = PictureBoxSizeMode.Zoom;
                pic.LoadFromFile(path);
                page.AddControl(pic);

                var applyBtn = new Button($"{title} Uygula", x, y + picH + 4, cardW, btnH);
                applyBtn.ClickAction = () =>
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
                };
                page.AddControl(applyBtn);
            }

            int colorSectionY = startY + 2 * (picH + btnH + 6 + rowGap) + 4;
            page.AddControl(new Label("Duz Renk Temalar:", 14, colorSectionY));

            int colorBtnY = colorSectionY + 24;
            AddColorButton(page, "Koyu Gri", Color.FromArgb(20, 20, 24), 14, colorBtnY);
            AddColorButton(page, "Gece Mavisi", Color.FromArgb(18, 28, 48), 182, colorBtnY);
            AddColorButton(page, "Zumrut", Color.FromArgb(16, 44, 42), 350, colorBtnY);

            _statusLabel = new Label("", 14, colorBtnY + 42) { Width = 492 };
            SetStatusFileName(Init.CurrentWallpaperPath);
            page.AddControl(_statusLabel);
        }

        private void AddColorButton(TabPage page, string title, Color color, int x, int y)
        {
            var btn = new Button(title, x, y, 156, 30);
            btn.ClickAction = () =>
            {
                Init.SetDesktopBackground(color);
                UserConfig.SaveBackgroundColor(color);
                if (_statusLabel != null)
                    _statusLabel.Text = "Aktif: " + title;
                Init.MarkSceneDirty();
                NotificationManager.Add("Ayarlar", title + " arka plan uygulandi.", NotificationType.Info, 3);
            };
            page.AddControl(btn);
        }

        private void BuildKeyboardTab(TabPage page)
        {
            page.AddControl(new Label("Klavye Duzeni Secimi (.config/keyboard-layout):", 14, 14) { Width = 492 });

            _keyboardListBox = new ListBox(14, 44, 492, 220);
            int activeIndex = 0;
            for (int i = 0; i < _keyboardLayouts.Length; i++)
            {
                _keyboardListBox.AddItem(_keyboardLayouts[i].Name);
                if (_keyboardLayouts[i].Code.Equals(UserConfig.CurrentKeyboardLayout, StringComparison.OrdinalIgnoreCase))
                    activeIndex = i;
            }
            _keyboardListBox.SelectIndex(activeIndex);
            page.AddControl(_keyboardListBox);

            var applyBtn = new Button("Klavye Duzenini Uygula", 14, 280, 220, 38)
            {
                ClickAction = ApplySelectedKeyboardLayout
            };
            page.AddControl(applyBtn);

            _keyboardStatusLabel = new Label("Aktif duzen: " + UserConfig.CurrentKeyboardLayout, 14, 332) { Width = 492 };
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
            page.AddControl(new Label("Ag Baglantisi ve DNS Ayarlari", 14, 14) { Width = 492 });

            _netStatusLabel = new Label("", 14, 44) { Width = 492 };
            _netIpLabel = new Label("", 14, 70) { Width = 492 };
            _netGatewayLabel = new Label("", 14, 96) { Width = 492 };
            page.AddControl(_netStatusLabel);
            page.AddControl(_netIpLabel);
            page.AddControl(_netGatewayLabel);

            page.AddControl(new Label("DNS Sunucusu:", 14, 132));
            _dnsInput = new TextBox(14, 156, 220, 36) { Text = NetworkManager.DnsServerIp, MaxLength = 45 };
            page.AddControl(_dnsInput);

            var saveDnsBtn = new Button("DNS Kaydet", 246, 156, 120, 36) { ClickAction = SaveDns };
            var dhcpBtn = new Button("DHCP Yenile", 378, 156, 128, 36) { ClickAction = RenewDhcp };
            page.AddControl(saveDnsBtn);
            page.AddControl(dhcpBtn);

            page.AddControl(new Label("Ping Testi (IP veya Alan Adi):", 14, 210));
            _pingInput = new TextBox(14, 234, 352, 36) { Text = "1.1.1.1", MaxLength = 64 };
            page.AddControl(_pingInput);

            var pingBtn = new Button("Ping At", 378, 234, 128, 36) { ClickAction = RunPingTest };
            page.AddControl(pingBtn);

            _netFeedbackLabel = new Label("", 14, 286) { Width = 492 };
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

        private void SetStatusFileName(string path)
        {
            if (_statusLabel == null)
                return;

            string fileName = string.IsNullOrEmpty(path) ? "Yok" : Path.GetFileName(path);
            _statusLabel.Text = "Aktif: " + fileName;
        }
    }
}
