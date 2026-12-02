using System;
using System.Collections.Generic;
using Holmium;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Shell;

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
        private Label? _userLabel;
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
            AppManager.Run(agent, 160, 120);
        }

        private PolkitAgent(PolkitAuthorizationRequest request) : base("Polkit Agent")
        {
            _currentRequest = request;
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Yetkilendirme";

            _actionLabel = new Label("", 18, 18);
            _actionLabel.Width = 460;
            _reasonLabel = new Label("", 18, 48);
            _reasonLabel.Width = 460;
            _userLabel = new Label("", 18, 88);
            _userLabel.Width = 310;
            _passwordInput = new TextBox(18, 114, 310, 38)
            {
                PasswordMode = true,
                MaxLength = 64,
                Focused = true
            };
            _statusLabel = new Label("", 18, 162);
            _statusLabel.Width = 460;

            var allowButton = new Button("Yetkilendir", 18, 198, 150, 40);
            allowButton.ClickAction = Authorize;
            var denyButton = new Button("Iptal", 178, 198, 150, 40);
            denyButton.ClickAction = Deny;

            Window.AddControl(_actionLabel);
            Window.AddControl(_reasonLabel);
            Window.AddControl(_userLabel);
            Window.AddControl(_passwordInput);
            Window.AddControl(_statusLabel);
            Window.AddControl(allowButton);
            Window.AddControl(denyButton);
            Window.UpdateSize();

            ShowCurrentRequest();
            Init.MarkSceneDirty();
        }

        private void ShowCurrentRequest()
        {
            if (_currentRequest == null)
            {
                FinishAgent();
                return;
            }

            if (_actionLabel != null)
                _actionLabel.Text = "Eylem: " + _currentRequest.ActionId;
            if (_reasonLabel != null)
                _reasonLabel.Text = ControlVisuals.Ellipsis(_currentRequest.Reason, 460);
            if (_userLabel != null)
                _userLabel.Text = "Kullanici parolasi (" + _currentRequest.UserName + "):";
            if (_passwordInput != null)
            {
                _passwordInput.Text = "";
                _passwordInput.Focused = true;
            }
            if (_statusLabel != null)
                _statusLabel.Text = "Kimlik dogrulama gerekiyor";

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

            if (!UserManager.VerifyPassword(_currentRequest.UserName, _passwordInput.Text))
            {
                _passwordInput.Text = "";
                _statusLabel.Text = "Parola hatali";
                _passwordInput.Focused = true;
                _failedAttempts++;
                if (_failedAttempts >= 5)
                {
                    CompleteCurrent(false);
                    ShowNextRequest();
                    return;
                }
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
