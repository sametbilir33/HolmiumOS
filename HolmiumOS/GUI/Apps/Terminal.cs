
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Terminal;

namespace HolmiumOS.GUI.Apps
{
    public class Terminal : AppBase
    {
        private TerminalSession? _session;
        private TerminalControl? _terminalControl;

        public Terminal() : base("Terminal") { }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Terminal";
            Window.SetSize(720, 480);

            _session = TerminalService.AttachSystemTerminal();

            _terminalControl = new TerminalControl(8, 8, Window.Width - 16, Window.Height - 48, _session)
            {
                Focused = true
            };

            Window.AddControl(_terminalControl);

            Init.MarkSceneDirty();
        }

        public override void Update()
        {
            _terminalControl?.UpdateBlink();
        }

        public override bool OnKeyDown(KeyEvent keyEvent)
        {
            if (_session == null || keyEvent.Type != KeyEvent.KeyEventType.Make)
                return false;

            if (keyEvent.Key == Key.Enter)
            {
                _session.ProcessKey(TerminalKey.Enter);
                return true;
            }

            if (keyEvent.Key == Key.Backspace)
            {
                _session.ProcessKey(TerminalKey.Backspace);
                return true;
            }

            if (keyEvent.KeyChar >= ' ' && keyEvent.KeyChar != '\x7F')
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
                TerminalService.DetachSystemTerminal(_session);

            _session = null;
        }
    }
}
