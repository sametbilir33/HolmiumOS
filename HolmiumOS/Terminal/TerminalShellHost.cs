using HolmiumOS.Terminal.Commands;
using HolmiumOS.Terminal.Shell;

namespace HolmiumOS.Terminal
{
    internal sealed class TerminalShellHost
    {
        private readonly TerminalSession _session;
        private readonly Executor _executor;
        private readonly TerminalOutputStream _outputStream;

        private Task? _shellTask;
        private int _started;
        private volatile bool _waitingForInput;

        public bool IsWaitingForInput => _waitingForInput;

        public TerminalShellHost(TerminalSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _executor = new Executor(CommandRegistry.CreateDefault());
            _outputStream = new TerminalOutputStream(_session);
        }

        public void EnsureStarted()
        {
            if (Interlocked.CompareExchange(ref _started, 1, 0) != 0)
                return;

            _shellTask = RunShellAsync();
        }

        public void RedrawPromptIfWaiting()
        {
            if (_waitingForInput)
                _session.Write("> ");
        }

        private async Task RunShellAsync()
        {
            try
            {
                while (_session.IsActive)
                {
                    _waitingForInput = true;
                    _session.Write("> ");

                    string line = await _session.Input.ReadLineAsync();

                    _waitingForInput = false;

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
                _waitingForInput = false;
                _session.WriteLine($"Shell stopped: {ex.Message}");
            }
            finally
            {
                _waitingForInput = false;
                _outputStream.Dispose();
            }
        }
    }
}