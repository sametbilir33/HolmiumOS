using System;
using System.Drawing;
using System.IO;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI
{
    internal static class LockScreen
    {
        private const int CardWidth = 520;
        private const int CardHeight = 196;
        private const int MaxPasswordLength = 64;

        private static bool _isActive;
        private static bool _isUnlocking;
        private static bool _inputArmed;
        private static bool _wasLeftPressed;
        private static long _animationStartedAt;
        private static long _lastCaretHalfSecond = -1;
        private static BitmapIcon? _lockIcon;
        private static Canvas? _cardCache;
        private static Canvas? _scrimCache;

        private static Panel? _cardPanel;
        private static Label? _titleLabel;
        private static Label? _subtitleLabel;
        private static TextBox? _passwordInput;
        private static Button? _unlockButton;
        private static Button? _logoutButton;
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

                if (_isUnlocking)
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

            _titleLabel = new Label("", 76, 22) { Width = 420 };
            _subtitleLabel = new Label("Devam etmek icin parolanizi girin", 76, 48) { Width = 420 };

            _passwordInput = new TextBox(24, 84, 328, 40)
            {
                PasswordMode = true,
                MaxLength = MaxPasswordLength,
                Focused = true
            };

            _unlockButton = new Button("Kilidi Ac", 364, 84, 132, 40)
            {
                ClickAction = TryUnlock
            };

            _statusLabel = new Label("", 24, 140) { Width = 328 };

            _logoutButton = new Button("Oturumu Kapat", 364, 136, 132, 36)
            {
                ClickAction = LogoutFromLockScreen
            };

            _cardPanel.AddControl(_titleLabel);
            _cardPanel.AddControl(_subtitleLabel);
            _cardPanel.AddControl(_passwordInput);
            _cardPanel.AddControl(_unlockButton);
            _cardPanel.AddControl(_statusLabel);
            _cardPanel.AddControl(_logoutButton);
        }

        internal static void Activate()
        {
            if (_isActive && !_isUnlocking)
                return;

            EnsureControls();

            _isActive = true;
            _isUnlocking = false;
            _inputArmed = false;
            _wasLeftPressed = MouseManager.LeftButton;
            _animationStartedAt = AnimationTiming.NowMs;
            _lastCaretHalfSecond = _animationStartedAt / 500;

            if (_titleLabel != null)
                _titleLabel.Text = "Oturum Kilitli - " + UserManager.CurrentUser;
            if (_passwordInput != null)
            {
                _passwordInput.Text = "";
                _passwordInput.Focused = true;
            }
            if (_statusLabel != null)
                _statusLabel.Text = "";
            if (_unlockButton != null)
                _unlockButton.Text = "Kilidi Ac";

            Init.MarkSceneDirty();
        }

        internal static void Deactivate()
        {
            _isActive = false;
            _isUnlocking = false;
            _inputArmed = false;
            if (_passwordInput != null)
                _passwordInput.Text = "";
            if (_statusLabel != null)
                _statusLabel.Text = "";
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
            if (_isUnlocking)
            {
                Init.MarkSceneDirty();
                if (progress >= 1f)
                {
                    UserManager.UnlockSession();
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

            int width = (int)canvas.Mode.Width;
            int height = (int)canvas.Mode.Height;

            float progress = GetAnimationProgress();
            float eased = AnimationTiming.Ease(progress);
            float factor = _isUnlocking ? 1f - eased : eased;

            if (factor >= 0.999f && !_isUnlocking)
                Init.DrawDesktopBackground(canvas);

            int scrimAlpha = Math.Clamp((int)(175f * factor), 0, 175);
            if (_scrimCache == null || _scrimCache.Width != width || _scrimCache.Height != height)
            {
                _scrimCache = new Canvas(width, height);
                _scrimCache.Clear(Color.FromArgb(255, 10, 13, 20));
            }
            if (scrimAlpha > 0)
                canvas.DrawCanvas(_scrimCache, 0, 0, (byte)scrimAlpha);

            int cardX = (width - CardWidth) / 2;
            int baseCardY = (height - CardHeight) / 2 + 20;
            int yOffset = (int)((1f - factor) * 20f);
            byte cardOpacity = (byte)Math.Clamp((int)(255f * factor), 0, 255);

            // Masaustu kilit ekrani ust saat/tarih bilgisi
            DateTime now = DateTime.Now;
            string clockHeader = now.ToString("HH:mm") + "   |   " + now.ToString("dd.MM.yyyy");
            int headerWidth = ControlVisuals.TextWidth(clockHeader);
            int headerAlpha = Math.Clamp((int)(255f * factor), 0, 255);
            ControlVisuals.TextAt(
                canvas,
                clockHeader,
                Color.FromArgb(headerAlpha, TextColor),
                (width - headerWidth) / 2,
                baseCardY - 42 + yOffset);

            if (_cardCache == null || _cardCache.Width != CardWidth || _cardCache.Height != CardHeight)
                _cardCache = new Canvas(CardWidth, CardHeight);

            _cardCache.Clear(Color.Transparent);
            _cardPanel.X = 0;
            _cardPanel.Y = 0;
            _cardPanel.Draw(_cardCache);

            _lockIcon ??= BitmapIcon.Load(Init.ResourcePath("Resources/Icons/lock.png"));
            _lockIcon.Draw(_cardCache, 24, 22, 40);

            if (cardOpacity > 0)
                canvas.DrawCanvas(_cardCache, cardX, baseCardY + yOffset, cardOpacity);

            if (progress < 1f || _isUnlocking)
                Init.MarkSceneDirty();
        }

        internal static void UpdateMouse(Canvas canvas)
        {
            if (!_isActive || _isUnlocking || canvas == null)
                return;

            EnsureControls();
            if (_cardPanel == null || _passwordInput == null || _unlockButton == null || _logoutButton == null)
                return;

            int width = (int)canvas.Mode.Width;
            int height = (int)canvas.Mode.Height;
            int cardX = (width - CardWidth) / 2;
            int cardY = (height - CardHeight) / 2 + 20;
            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool leftPressed = MouseManager.LeftButton;

            _cardPanel.X = cardX;
            _cardPanel.Y = cardY;
            _cardPanel.UpdateInput(mx, my, leftPressed);

            if (!leftPressed)
                _inputArmed = true;

            if (_inputArmed && leftPressed && !_wasLeftPressed)
            {
                if (ContainsControl(cardX, cardY, _unlockButton, mx, my))
                    _unlockButton.Click();
                else if (ContainsControl(cardX, cardY, _logoutButton, mx, my))
                    _logoutButton.Click();
                else if (ContainsControl(cardX, cardY, _passwordInput, mx, my))
                    _passwordInput.Click();

                Init.MarkSceneDirty();
            }

            _wasLeftPressed = leftPressed;
        }

        internal static void HandleKeyboard()
        {
            if (!_isActive || _isUnlocking || _passwordInput == null)
                return;

            if (!KeyboardManager.TryReadKey(out KeyEvent? keyEvent) ||
                keyEvent == null ||
                keyEvent.Type != KeyEvent.KeyEventType.Make)
                return;

            if (keyEvent.Key == Key.Enter)
            {
                TryUnlock();
                return;
            }

            if (keyEvent.Key == Key.Escape)
            {
                _passwordInput.Text = "";
                if (_statusLabel != null)
                    _statusLabel.Text = "";
                Init.MarkSceneDirty();
                return;
            }

            _passwordInput.Focused = true;
            _passwordInput.KeyPressed(keyEvent);
            if (_statusLabel != null && !string.IsNullOrEmpty(_statusLabel.Text))
                _statusLabel.Text = "";

            Init.MarkSceneDirty();
        }

        private static void TryUnlock()
        {
            if (_passwordInput == null || _statusLabel == null)
                return;

            string enteredPassword = _passwordInput.Text ?? "";

            try
            {
                if (!UserManager.VerifyPassword(UserManager.CurrentUser, enteredPassword))
                {
                    _passwordInput.Text = "";
                    _passwordInput.Focused = true;
                    _statusLabel.Text = "Parola hatali.";
                    Init.MarkSceneDirty();
                    return;
                }
            }
            catch (IOException)
            {
                _passwordInput.Text = "";
                _statusLabel.Text = "Parola dosyasi okunamadi.";
                Init.MarkSceneDirty();
                return;
            }
            catch (UnauthorizedAccessException)
            {
                _passwordInput.Text = "";
                _statusLabel.Text = "Parola dosyasina erisim reddedildi.";
                Init.MarkSceneDirty();
                return;
            }

            _passwordInput.Text = "";
            _statusLabel.Text = "";
            if (_unlockButton != null)
                _unlockButton.Text = "Aciliyor...";
            _isUnlocking = true;
            _animationStartedAt = AnimationTiming.NowMs;
            Init.MarkSceneDirty();
        }

        private static void LogoutFromLockScreen()
        {
            Deactivate();
            WindowManager.CloseAll();
            Taskbar.MenuOpen = false;
            UserManager.Logout();
            Init.MarkSceneDirty();
        }

        private static bool ContainsControl(int parentX, int parentY, Control control, int mx, int my)
        {
            int ax = parentX + control.X;
            int ay = parentY + control.Y;
            return mx >= ax && mx < ax + control.Width && my >= ay && my < ay + control.Height;
        }
    }
}
