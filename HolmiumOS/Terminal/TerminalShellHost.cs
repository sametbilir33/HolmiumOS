using HolmiumOS.System;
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
        private readonly object _commandLock = new object();
        private CancellationTokenSource? _activeCommandCancellation;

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
                await RunShellLevelAsync(1);

                if (_session.IsActive)
                    _session.Close();
            }
            catch (OperationCanceledException)
            {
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

        private async Task RunShellLevelAsync(int depth)
        {
            while (_session.IsActive)
            {
                _session.Write(GetPrompt());

                string line = await _session.Input.ReadLineAsync();

                if (!_session.IsActive)
                    return;

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                string command = line.Trim();

                if (command == "bash")
                {
                    await RunShellLevelAsync(depth + 1);
                    continue;
                }

                if (command == "exit")
                    return;

                try
                {
                    Lexer lexer = new Lexer(line, _session.LastExitCode);
                    Parser parser = new Parser(lexer.Tokenize());
                    ShellNode node = parser.Parse();

                    using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(_session.CancellationToken);

                    lock (_commandLock)
                        _activeCommandCancellation = cancellation;

                    try
                    {
                        _session.LastExitCode = await ShellRunner.ExecuteAsync(node, _executor, _session, Stream.Null, _outputStream, _outputStream, cancellation.Token);
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        _session.LastExitCode = 130;
                    }
                    finally
                    {
                        lock (_commandLock)
                        {
                            if (ReferenceEquals(_activeCommandCancellation, cancellation))
                                _activeCommandCancellation = null;
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (_session.IsActive)
                        _session.WriteLine($"Error: {ex.Message}");
                }
            }
        }

        public void Interrupt()
        {
            lock (_commandLock)
            {
                if (_activeCommandCancellation != null)
                {
                    _activeCommandCancellation.Cancel();
                    _session.WriteLine("^C");
                    return;
                }
            }

            _session.InterruptInput();
        }

        private string GetPrompt()
        {
            string username = UserManager.CurrentUser;
            string hostname = HostnameManager.Hostname;
            string directory = _session.WorkingDirectory;
            string home = UserManager.HomeDirectory;

            if (directory.Equals(home, StringComparison.OrdinalIgnoreCase))
                directory = "~";
            else if (directory.StartsWith(home.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase))
                directory = "~" + directory.Substring(home.TrimEnd('/').Length);

            string privilege = UserManager.IsRoot || Polkit.IsElevated ? "#" : "$";

            return $"{username}@{hostname}:{directory}{privilege} ";
        }
    }
}
