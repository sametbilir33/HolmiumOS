using System;
using Cosmos.Kernel.System;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
    public class Login : AppBase
    {
        private const int Margin = 20;
        private const int ContentW = 300;
        private const int Gap = 12;

        private TextBox? usernameTextBox;
        private TextBox? passwordTextBox;
        private Label? statusLabel;

        public Login() : base("Giriş Yap")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Giriş Yap";

            // Başlık bölümü
            Window.AddControl(new Label("HolmiumOS", Margin, 24));
            Window.AddControl(new Label("Hesabınıza giriş yapın", Margin, 56));

            // Kullanıcı adı
            Window.AddControl(new Label("Kullanıcı adı", Margin, 104));
            usernameTextBox = new TextBox(Margin, 128, ContentW, 44)
            {
                Text = "",
                MaxLength = 32
            };
            Window.AddControl(usernameTextBox);

            // Şifre
            Window.AddControl(new Label("Şifre", Margin, 188));
            passwordTextBox = new TextBox(Margin, 212, ContentW, 44)
            {
                Text = "",
                MaxLength = 64,
                PasswordMode = true
            };
            Window.AddControl(passwordTextBox);

            // Durum mesajı (sadece hata/bilgi olduğunda dolu)
            statusLabel = new Label("", Margin, 268) { Width = ContentW };
            Window.AddControl(statusLabel);

            // Ana işlem
            Window.AddControl(new Button("Giriş Yap", Margin, 306, ContentW, 50)
            {
                ClickAction = OnLoginButtonClick
            });

            // İkincil işlemler: eşit genişlikte iki buton
            int halfW = (ContentW - Gap) / 2;
            Window.AddControl(new Button("Yeniden Başlat", Margin, 372, halfW, 44)
            {
                ClickAction = OnRebootClick
            });
            Window.AddControl(new Button("Kapat", Margin + halfW + Gap, 372, halfW, 44)
            {
                ClickAction = OnShutdownClick
            });

            usernameTextBox.Focused = true;
        }

        public override bool OnKeyDown(KeyEvent keyEvent)
        {
            if (keyEvent.Key == Key.Enter)
            {
                OnLoginButtonClick();
                return true;
            }

            return false;
        }

        private void OnLoginButtonClick()
        {
            if (usernameTextBox == null || passwordTextBox == null || statusLabel == null)
                return;

            string username = usernameTextBox.Text;
            string password = passwordTextBox.Text;

            if (string.IsNullOrWhiteSpace(username))
            {
                SetStatus("Kullanıcı adı boş bırakılamaz.");
                return;
            }

            try
            {
                SetStatus("Doğrulanıyor...");

                if (UserManager.Login(username, password))
                {
                    UserConfig.ApplyForCurrentUser();
                    SendNotification("Sistem", "Giriş başarılı! Hoş geldiniz.", NotificationType.Success, 5);

                    if (Window != null)
                        WindowManager.Remove(Window);
                }
                else
                {
                    passwordTextBox.Text = "";
                    SetStatus("Kullanıcı adı veya şifre hatalı.");
                }
            }
            catch (Exception ex)
            {
                SetStatus("Giriş hatası: " + ex.GetType().Name);
            }
        }

        private void SetStatus(string text)
        {
            if (statusLabel != null)
                statusLabel.Text = text;
            Init.MarkSceneDirty();
        }

        private void OnRebootClick()
        {
            Power.Reboot();
        }

        private void OnShutdownClick()
        {
            Power.Shutdown();
        }

        public override void Close()
        {
        }
    }
}