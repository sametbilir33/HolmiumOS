using System.Drawing;
using Cosmos.Kernel.System;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI
{
    internal static class LoginScreen
    {
        private const int CardWidth = 460;
        private const int CardHeight = 390;
        private const int MaxUsernameLength = 32;
        private const int MaxPasswordLength = 64;

        private static bool _isActive;
        private static bool _isLoggingIn;
        private static bool _inputArmed;
        private static bool _wasLeftPressed;
        private static long _animationStartedAt;
        private static long _lastCaretHalfSecond = -1;

        private static Canvas? _cardCache;
        private static Canvas? _scrimCache;
        private static Panel? _cardPanel;

        private static TextBox? _usernameInput;
        private static TextBox? _passwordInput;
        private static Button? _loginButton;
        private static Button? _rebootButton;
        private static Button? _shutdownButton;
        private static Label? _statusLabel;

        private static readonly Color TextColor = Color.FromArgb(244, 245, 248);
        private static readonly Color MutedTextColor = Color.FromArgb(185, 190, 202);
        private static readonly Color CardBackColor = Color.FromArgb(242, 30, 34, 44);
        private static readonly Color CardBorderColor = Color.FromArgb(95, 120, 140, 175);

        internal static bool IsActive => _isActive;

        internal static bool NeedsSceneUnderneath
        {
            get
            {
                if (!_isActive)
                    return false;

                if (_isLoggingIn)
                    return true;

                return GetAnimationProgress() < 1f;
            }
        }

        private static void EnsureControls()
        {
            if (_cardPanel != null)
                return;

            _cardPanel = new Panel(0, 0, CardWidth, CardHeight)
            {
                BackColor = CardBackColor,
                BorderColor = CardBorderColor,
                CornerRadius = 14f,
                ShowBorder = true
            };

            Label title = new Label("HolmiumOS", 28, 22)
            {
                Width = 400
            };

            Label subtitle = new Label("Hesabiniza giris yapin", 28, 52)
            {
                Width = 400
            };

            Label usernameLabel = new Label("Kullanici adi", 28, 94);
            Label passwordLabel = new Label("Parola", 28, 164);

            _usernameInput = new TextBox(28, 118, 404, 40)
            {
                MaxLength = MaxUsernameLength,
                Focused = true
            };

            _passwordInput = new TextBox(28, 188, 404, 40)
            {
                MaxLength = MaxPasswordLength,
                PasswordMode = true
            };

            _statusLabel = new Label("", 28, 242)
            {
                Width = 404
            };

            _loginButton = new Button("Giris Yap", 28, 272, 404, 40)
            {
                ClickAction = TryLogin
            };

            _rebootButton = new Button("Yeniden Baslat", 28, 328, 195, 40)
            {
                ClickAction = Reboot
            };

            _shutdownButton = new Button("Kapat", 237, 328, 195, 40)
            {
                ClickAction = Shutdown
            };

            _cardPanel.AddControl(title);
            _cardPanel.AddControl(subtitle);
            _cardPanel.AddControl(usernameLabel);
            _cardPanel.AddControl(passwordLabel);
            _cardPanel.AddControl(_usernameInput);
            _cardPanel.AddControl(_passwordInput);
            _cardPanel.AddControl(_statusLabel);
            _cardPanel.AddControl(_loginButton);
            _cardPanel.AddControl(_rebootButton);
            _cardPanel.AddControl(_shutdownButton);
        }

        internal static void Activate()
        {
            EnsureControls();

            if (_isActive && !_isLoggingIn)
                return;

            _isActive = true;
            _isLoggingIn = false;
            _inputArmed = false;
            _wasLeftPressed = MouseManager.LeftButton;
            _animationStartedAt = AnimationTiming.NowMs;
            _lastCaretHalfSecond = _animationStartedAt / 500;

            if (_usernameInput != null)
            {
                _usernameInput.Text = "";
                _usernameInput.Focused = true;
            }

            if (_passwordInput != null)
            {
                _passwordInput.Text = "";
                _passwordInput.Focused = false;
            }

            if (_statusLabel != null)
                _statusLabel.Text = "";

            if (_loginButton != null)
                _loginButton.Text = "Giris Yap";

            Init.MarkSceneDirty();
        }

        internal static void Deactivate()
        {
            _isActive = false;
            _isLoggingIn = false;
            _inputArmed = false;

            if (_usernameInput != null)
                _usernameInput.Text = "";

            if (_passwordInput != null)
                _passwordInput.Text = "";

            if (_statusLabel != null)
                _statusLabel.Text = "";

            if (_loginButton != null)
                _loginButton.Text = "Giris Yap";
        }

        private static float GetAnimationProgress()
        {
            return Math.Clamp(
                (AnimationTiming.NowMs - _animationStartedAt) / (float)AnimationTiming.TransitionDurationMs,
                0f,
                1f);
        }

        internal static void UpdateAnimation()
        {
            if (!_isActive)
                return;

            float progress = GetAnimationProgress();
            if (_isLoggingIn)
            {
                Init.MarkSceneDirty();
                if (progress >= 1f)
                {
                    UserConfig.ApplyForCurrentUser();
                    Deactivate();
                    Init.MarkSceneDirty();
                }
                return;
            }

            if (progress < 1f)
            {
                Init.MarkSceneDirty();
                return;
            }

            long caretHalfSecond = AnimationTiming.NowMs / 500;
            if (caretHalfSecond != _lastCaretHalfSecond)
            {
                _lastCaretHalfSecond = caretHalfSecond;
                Init.MarkSceneDirty();
            }
        }

        internal static void Draw(Canvas canvas)
        {
            if (canvas == null || !_isActive)
                return;

            EnsureControls();

            if (_cardPanel == null)
                return;

            int width = canvas.Mode.Width;
            int height = canvas.Mode.Height;

            float progress = GetAnimationProgress();
            float eased = AnimationTiming.Ease(progress);
            float factor = _isLoggingIn ? 1f - eased : eased;

            if (factor >= 0.999f && !_isLoggingIn)
                Init.DrawDesktopBackground(canvas);

            int scrimAlpha = Math.Clamp((int)(190f * factor), 0, 190);
            if (_scrimCache == null ||
                _scrimCache.Width != width ||
                _scrimCache.Height != height)
            {
                _scrimCache = new Canvas(width, height);
                _scrimCache.Clear(Color.FromArgb(255, 10, 13, 20));
            }

            if (scrimAlpha > 0)
                canvas.DrawCanvas(_scrimCache, 0, 0, (byte)scrimAlpha);

            int cardX = (width - CardWidth) / 2;
            int baseCardY = (height - CardHeight) / 2;
            int yOffset = (int)((1f - factor) * 20f);
            byte cardOpacity = (byte)Math.Clamp((int)(255f * factor), 0, 255);

            DateTime now = DateTime.Now;
            string clockText = now.ToString("HH:mm") + "   |   " + now.ToString("dd.MM.yyyy");
            int clockWidth = ControlVisuals.TextWidth(clockText);
            int headerAlpha = Math.Clamp((int)(255f * factor), 0, 255);

            ControlVisuals.TextAt(
                canvas,
                clockText,
                Color.FromArgb(headerAlpha, TextColor),
                (width - clockWidth) / 2,
                baseCardY - 42 + yOffset);

            if (_cardCache == null ||
                _cardCache.Width != CardWidth ||
                _cardCache.Height != CardHeight)
            {
                _cardCache = new Canvas(CardWidth, CardHeight);
            }

            _cardCache.Clear(Color.Transparent);

            _cardPanel.X = 0;
            _cardPanel.Y = 0;
            _cardPanel.Draw(_cardCache);

            if (cardOpacity > 0)
                canvas.DrawCanvas(_cardCache, cardX, baseCardY + yOffset, cardOpacity);

            if (progress < 1f || _isLoggingIn)
                Init.MarkSceneDirty();
        }

        internal static void UpdateMouse(Canvas canvas)
        {
            if (!_isActive || _isLoggingIn || canvas == null)
                return;

            EnsureControls();

            if (_cardPanel == null ||
                _usernameInput == null ||
                _passwordInput == null ||
                _loginButton == null)
                return;

            int cardX = (canvas.Mode.Width - CardWidth) / 2;
            int cardY = (canvas.Mode.Height - CardHeight) / 2;

            int mx = MouseManager.X;
            int my = MouseManager.Y;
            bool leftPressed = MouseManager.LeftButton;

            _cardPanel.X = cardX;
            _cardPanel.Y = cardY;
            _cardPanel.UpdateInput(mx, my, leftPressed);

            if (!leftPressed)
                _inputArmed = true;

            if (_inputArmed && leftPressed && !_wasLeftPressed)
            {
                if (ContainsControl(cardX, cardY, _loginButton, mx, my))
                    _loginButton.Click();
                else if (_rebootButton != null && ContainsControl(cardX, cardY, _rebootButton, mx, my))
                    _rebootButton.Click();
                else if (_shutdownButton != null && ContainsControl(cardX, cardY, _shutdownButton, mx, my))
                    _shutdownButton.Click();
                else if (ContainsControl(cardX, cardY, _usernameInput, mx, my))
                {
                    _usernameInput.Focused = true;
                    _passwordInput.Focused = false;
                }
                else if (ContainsControl(cardX, cardY, _passwordInput, mx, my))
                {
                    _usernameInput.Focused = false;
                    _passwordInput.Focused = true;
                }

                Init.MarkSceneDirty();
            }

            _wasLeftPressed = leftPressed;
        }

        internal static void HandleKeyboard()
        {
            if (!_isActive || _isLoggingIn || _usernameInput == null || _passwordInput == null)
                return;

            if (!KeyboardManager.TryReadKey(out KeyEvent? keyEvent) ||
                keyEvent == null ||
                keyEvent.Type != KeyEvent.KeyEventType.Make)
                return;

            if (keyEvent.Key == Key.Enter)
            {
                TryLogin();
                return;
            }

            if (keyEvent.Key == Key.Escape)
            {
                _usernameInput.Text = "";
                _passwordInput.Text = "";

                if (_statusLabel != null)
                    _statusLabel.Text = "";

                _usernameInput.Focused = true;
                _passwordInput.Focused = false;

                Init.MarkSceneDirty();
                return;
            }

            if (_usernameInput.Focused)
            {
                _usernameInput.KeyPressed(keyEvent);
            }
            else
            {
                _passwordInput.Focused = true;
                _passwordInput.KeyPressed(keyEvent);
            }

            if (_statusLabel != null)
                _statusLabel.Text = "";

            Init.MarkSceneDirty();
        }

        private static void TryLogin()
        {
            if (_usernameInput == null ||
                _passwordInput == null ||
                _statusLabel == null)
                return;

            string username = _usernameInput.Text;
            string password = _passwordInput.Text;

            if (string.IsNullOrWhiteSpace(username))
            {
                SetStatus("Kullanici adi bos birakilamaz.");
                _usernameInput.Focused = true;
                _passwordInput.Focused = false;
                return;
            }

            try
            {
                SetStatus("Dogrulaniyor...");

                if (!UserManager.Login(username, password))
                {
                    _passwordInput.Text = "";
                    _usernameInput.Focused = false;
                    _passwordInput.Focused = true;
                    SetStatus("Kullanici adi veya parola hatali.");
                    return;
                }

                _passwordInput.Text = "";
                _statusLabel.Text = "";
                if (_loginButton != null)
                    _loginButton.Text = "Giris yapiliyor...";
                _isLoggingIn = true;
                _animationStartedAt = AnimationTiming.NowMs;
                Init.MarkSceneDirty();
            }
            catch (Exception ex)
            {
                _passwordInput.Text = "";
                SetStatus("Giris hatasi: " + ex.GetType().Name);
            }
        }

        private static void SetStatus(string message)
        {
            if (_statusLabel != null)
                _statusLabel.Text = message;

            Init.MarkSceneDirty();
        }

        private static void Reboot()
        {
            Power.Reboot();
        }

        private static void Shutdown()
        {
            Power.Shutdown();
        }

        private static bool ContainsControl(
            int parentX,
            int parentY,
            Control control,
            int mx,
            int my)
        {
            int x = parentX + control.X;
            int y = parentY + control.Y;

            return mx >= x &&
                   mx < x + control.Width &&
                   my >= y &&
                   my < y + control.Height;
        }
    }
}