using System;
using System.IO;
using System.Threading.Tasks;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Terminal;
using HolmiumOS.Terminal.Commands;
using HolmiumOS.Terminal.Shell;

namespace HolmiumOS.GUI.Apps
{
    public class Terminal : AppBase
    {
        private TerminalSession? _session;
        private TerminalControl? _terminalControl;
        private Executor? _executor;
        private Task? _shellTask;
        private TerminalOutputStream? _outputStream;

        public Terminal() : base("Terminal") { }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Terminal";
            Window.SetSize(720, 480);

            TerminalService.Initialize();
            _session = TerminalService.SystemSession;

            _terminalControl = new TerminalControl(8, 8, Window.Width - 16, Window.Height - 48, _session)
            {
                Focused = true
            };

            Window.AddControl(_terminalControl);

            CommandRegistry registry = CommandRegistry.CreateDefault();
            _executor = new Executor(registry);
            _outputStream = new TerminalOutputStream(_session);

            _shellTask = RunShellAsync();

            Init.MarkSceneDirty();
        }

        private async Task RunShellAsync()
        {
            if (_session == null || _executor == null || _outputStream == null)
                return;

            try
            {
                while (_session.IsActive)
                {
                    _session.Write("> ");

                    string line = await _session.Input.ReadLineAsync();

                    if (!_session.IsActive)
                        break;

                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    try
                    {
                        Lexer lexer = new Lexer(line);
                        Parser parser = new Parser(lexer.Tokenize());
                        ShellNode node = parser.Parse();

                        await ShellRunner.ExecuteAsync(node, _executor, _session, Stream.Null, _outputStream, _outputStream);
                    }
                    catch (Exception ex)
                    {
                        _session.WriteLine($"Error: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                _session.WriteLine($"Shell stopped: {ex.Message}");
            }
            finally
            {
                _outputStream?.Dispose();
                _outputStream = null;
            }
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
            _session = null;
        }
    }
}