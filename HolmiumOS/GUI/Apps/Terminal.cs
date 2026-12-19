using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Terminal;

namespace HolmiumOS.GUI.Apps
{
    public class Terminal : AppBase
    {
        private TerminalSession? _session;
        private TerminalControl? _terminalControl;
        private TerminalShellHost? _shellHost;

        public Terminal() : base("Terminal") { }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Terminal";
            Window.SetSize(720, 480);

            _session = TerminalService.CreateSession();

            _terminalControl = new TerminalControl(8, 8, Window.Width - 16, Window.Height - 48, _session)
            {
                Focused = true
            };

            Window.AddControl(_terminalControl);

            _shellHost = new TerminalShellHost(_session);
            _shellHost.Start();

            Init.MarkSceneDirty();
        }

        public override void Update()
        {
            if (_session != null && !_session.IsActive)
            {
                AppManager.Close(this);
                return;
            }

            _terminalControl?.UpdateBlink();
        }


        public override bool OnKeyDown(KeyEvent keyEvent)
        {
            if (_session == null || keyEvent.Type != KeyEvent.KeyEventType.Make)
                return false;

            bool control = (keyEvent.Modifiers & ConsoleModifiers.Control) != 0;
            bool alt = (keyEvent.Modifiers & ConsoleModifiers.Alt) != 0;
            bool altGr = control && alt;
            bool controlShortcut = control && !altGr;

            if (controlShortcut)
            {
                switch (keyEvent.Key)
                {
                    case Key.A:
                        _session.ProcessKey(TerminalKey.Home);
                        return true;

                    case Key.E:
                        _session.ProcessKey(TerminalKey.End);
                        return true;

                    case Key.H:
                        _session.ProcessKey(TerminalKey.Backspace);
                        return true;

                    case Key.D:
                        _session.ProcessKey(TerminalKey.Delete);
                        return true;
                    case Key.C:
                        _shellHost?.Interrupt();
                        return true;
                }
            }

            switch (keyEvent.Key)
            {
                case Key.Enter:
                    _session.ProcessKey(TerminalKey.Enter);
                    return true;

                case Key.Backspace:
                    _session.ProcessKey(TerminalKey.Backspace);
                    return true;

                case Key.Delete:
                    _session.ProcessKey(TerminalKey.Delete);
                    return true;

                case Key.LeftArrow:
                    _session.ProcessKey(TerminalKey.Left);
                    return true;

                case Key.RightArrow:
                    _session.ProcessKey(TerminalKey.Right);
                    return true;

                case Key.UpArrow:
                    _session.ProcessKey(TerminalKey.Up);
                    return true;

                case Key.DownArrow:
                    _session.ProcessKey(TerminalKey.Down);
                    return true;

                case Key.Home:
                    _session.ProcessKey(TerminalKey.Home);
                    return true;

                case Key.End:
                    _session.ProcessKey(TerminalKey.End);
                    return true;
            }

            if ((!control || altGr) && keyEvent.KeyChar >= ' ' && keyEvent.KeyChar != '\x7F')
            {
                _session.ProcessCharacter(keyEvent.KeyChar);
                return true;
            }

            return false;
        }

        public override void Close()
        {
            _terminalControl?.Detach();
            _terminalControl = null;

            if (_session != null)
            {
                TerminalService.CloseSession(_session.Id);
                _session = null;
            }

            _shellHost = null;
        }
    }
}