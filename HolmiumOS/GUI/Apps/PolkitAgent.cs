using System;
using System.Collections.Generic;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
    public class PolkitAgent : AppBase
    {
        private static PolkitAgent? _activeAgent;
        private static bool _initialized;

        private readonly Queue<PolkitAuthorizationRequest> _requests =
            new Queue<PolkitAuthorizationRequest>();
        private PolkitAuthorizationRequest? _currentRequest;
        private Label? _actionLabel;
        private Label? _reasonLabel;
        private Label? _requesterLabel;
        private Label? _passwordLabel;
        private Label? _statusLabel;
        private TextBox? _passwordInput;
        private int _failedAttempts;

        internal static void Initialize()
        {
            if (_initialized)
                return;

            _initialized = true;
            Polkit.AuthorizationRequested += HandleAuthorizationRequested;
        }

        private static void HandleAuthorizationRequested(PolkitAuthorizationRequest request)
        {
            if (_activeAgent != null)
            {
                _activeAgent._requests.Enqueue(request);
                return;
            }

            var agent = new PolkitAgent(request);
            _activeAgent = agent;
            AppManager.Run(agent, 180, 140);
        }

        private PolkitAgent(PolkitAuthorizationRequest request) : base("Yonetici Yetkilendirmesi")
        {
            _currentRequest = request;
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Yonetici Yetkilendirmesi";

            _actionLabel = new Label("", 18, 16) { Width = 440 };
            _reasonLabel = new Label("", 18, 44) { Width = 440 };
            _requesterLabel = new Label("", 18, 70) { Width = 440 };
            _passwordLabel = new Label("Root parolasi:", 18, 102) { Width = 440 };
            _passwordInput = new TextBox(18, 128, 440, 38)
            {
                PasswordMode = true,
                MaxLength = 64,
                Focused = true
            };
            _statusLabel = new Label("", 18, 176) { Width = 440 };

            var allowButton = new Button("Yetkilendir", 18, 212, 212, 40);
            allowButton.ClickAction = Authorize;
            var denyButton = new Button("Iptal", 246, 212, 212, 40);
            denyButton.ClickAction = Deny;

            Window.AddControl(_actionLabel);
            Window.AddControl(_reasonLabel);
            Window.AddControl(_requesterLabel);
            Window.AddControl(_passwordLabel);
            Window.AddControl(_passwordInput);
            Window.AddControl(_statusLabel);
            Window.AddControl(allowButton);
            Window.AddControl(denyButton);
            Window.UpdateSize();

            ShowCurrentRequest();
            Init.MarkSceneDirty();
        }

        public override bool OnKeyDown(KeyEvent keyEvent)
        {
            if (keyEvent.Key == Key.Enter)
            {
                Authorize();
                return true;
            }

            if (keyEvent.Key == Key.Escape)
            {
                Deny();
                return true;
            }

            return false;
        }

        private void ShowCurrentRequest()
        {
            if (_currentRequest == null)
            {
                FinishAgent();
                return;
            }

            if (_actionLabel != null)
                _actionLabel.Text = "Islem: " + PolkitActions.GetDisplayTitle(_currentRequest.ActionId);
            if (_reasonLabel != null)
                _reasonLabel.Text = ControlVisuals.Ellipsis(_currentRequest.Reason, 440);
            if (_requesterLabel != null)
                _requesterLabel.Text = "Istek sahibi: " + _currentRequest.UserName + "  (Yetkili: root)";
            if (_passwordLabel != null)
                _passwordLabel.Text = "Root parolasi:";
            if (_passwordInput != null)
            {
                _passwordInput.Text = "";
                _passwordInput.Focused = true;
            }
            if (_statusLabel != null)
                _statusLabel.Text = "Devam etmek icin root parolasini girin.";

            Init.MarkSceneDirty();
        }

        private void Authorize()
        {
            if (_currentRequest == null || _passwordInput == null || _statusLabel == null)
                return;

            if (!UserManager.IsLoggedIn ||
                !UserManager.CurrentUser.Equals(_currentRequest.UserName, StringComparison.OrdinalIgnoreCase))
            {
                _statusLabel.Text = "Oturum degisti; yetki verilemedi.";
                CompleteCurrent(false);
                ShowNextRequest();
                return;
            }

            if (!UserManager.UserExists("root"))
            {
                _statusLabel.Text = "Root hesabi bulunamadi.";
                CompleteCurrent(false);
                ShowNextRequest();
                return;
            }

            bool verified;
            try
            {
                verified = UserManager.VerifyPassword("root", _passwordInput.Text);
            }
            catch
            {
                _passwordInput.Text = "";
                _statusLabel.Text = "Parola dogrulama dosyasi okunamadi.";
                CompleteCurrent(false);
                ShowNextRequest();
                return;
            }

            if (!verified)
            {
                _passwordInput.Text = "";
                _passwordInput.Focused = true;
                _failedAttempts++;
                if (_failedAttempts >= 5)
                {
                    _statusLabel.Text = "Cok fazla hatali deneme.";
                    CompleteCurrent(false);
                    ShowNextRequest();
                    return;
                }

                _statusLabel.Text = "Root parolasi hatali (kalan deneme: " + (5 - _failedAttempts) + ").";
                Init.MarkSceneDirty();
                return;
            }

            _failedAttempts = 0;
            CompleteCurrent(true);
            ShowNextRequest();
        }

        private void Deny()
        {
            CompleteCurrent(false);
            ShowNextRequest();
        }

        private void CompleteCurrent(bool authenticated)
        {
            if (_currentRequest == null)
                return;

            long requestId = _currentRequest.Id;
            _currentRequest = null;
            Polkit.CompleteRequest(requestId, authenticated);
        }

        private void ShowNextRequest()
        {
            _currentRequest = _requests.Count > 0 ? _requests.Dequeue() : null;
            if (_currentRequest == null)
            {
                FinishAgent();
                return;
            }

            _failedAttempts = 0;
            ShowCurrentRequest();
        }

        private void FinishAgent()
        {
            _activeAgent = null;
            AppManager.Close(this);
        }

        public override void Close()
        {
            CompleteCurrent(false);
            while (_requests.Count > 0)
                Polkit.CompleteRequest(_requests.Dequeue().Id, false);

            if (_activeAgent == this)
                _activeAgent = null;
        }
    }
}
