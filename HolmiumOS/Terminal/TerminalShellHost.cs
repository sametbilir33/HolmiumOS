using HolmiumOS.Terminal.Commands;
using HolmiumOS.Terminal.Shell;

namespace HolmiumOS.Terminal
{
    internal sealed class TerminalShellHost
    {
        private readonly TerminalSession _session;
        private readonly Executor _executor;
        private readonly TerminalOutputStream _outputStream;
        private int _started;

        public TerminalShellHost(TerminalSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _executor = new Executor(CommandRegistry.CreateDefault());
            _outputStream = new TerminalOutputStream(_session);
        }

        public void Start()
        {
            if (Interlocked.CompareExchange(ref _started, 1, 0) != 0)
                return;

            _ = RunShellAsync();
        }

        private async Task RunShellAsync()
        {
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
                        if (_session.IsActive)
                            _session.WriteLine($"Error: {ex.Message}");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Session kapatıldığında bekleyen input iptal edilir.
            }
            catch (Exception ex)
            {
                if (_session.IsActive)
                    _session.WriteLine($"Shell stopped: {ex.Message}");
            }
            finally
            {
                _outputStream.Dispose();
            }
        }
    }
}