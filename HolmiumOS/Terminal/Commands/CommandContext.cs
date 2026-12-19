using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands
{
    public sealed class CommandContext
    {
        public Stream StandardInput { get; }
        public Stream StandardOutput { get; }
        public Stream StandardError { get; }
        public CancellationToken CancellationToken { get; }
        public EnvironmentVariables EnvironmentVariables { get; }
        public TerminalSession? Session { get; }
        public string WorkingDirectory { get; private set; }

        private readonly Action? _clearScreen;
        private readonly Action? _closeTerminal;
        private readonly Action<string> _setWorkingDirectory;
        private readonly Func<bool, bool, Task<string>>? _readLine;
        private readonly Func<string[], int>? _executeCommand;

        public CommandContext(Stream standardInput, Stream standardOutput, Stream standardError, string workingDirectory, Action<string> setWorkingDirectory, Action? clearScreen = null, Func<bool, bool, Task<string>>? readLine = null, Func<string[], int>? executeCommand = null, Action? closeTerminal = null, CancellationToken cancellationToken = default, EnvironmentVariables? environmentVariables = null, TerminalSession? session = null)
        {
            StandardInput = standardInput ?? throw new ArgumentNullException(nameof(standardInput));
            StandardOutput = standardOutput ?? throw new ArgumentNullException(nameof(standardOutput));
            StandardError = standardError ?? throw new ArgumentNullException(nameof(standardError));
            WorkingDirectory = workingDirectory;
            _setWorkingDirectory = setWorkingDirectory ?? throw new ArgumentNullException(nameof(setWorkingDirectory));
            _clearScreen = clearScreen;
            _readLine = readLine;
            _executeCommand = executeCommand;
            _closeTerminal = closeTerminal;
            CancellationToken = cancellationToken;
            EnvironmentVariables = environmentVariables ?? new EnvironmentVariables();
            Session = session;
        }

        public void ThrowIfCancellationRequested() => CancellationToken.ThrowIfCancellationRequested();
        public void ClearScreen() => _clearScreen?.Invoke();
        public void CloseTerminal() => _closeTerminal?.Invoke();
        public string ResolvePath(string path) => FileSystemManager.ResolvePath(path, WorkingDirectory);

        public void SetWorkingDirectory(string path)
        {
            WorkingDirectory = path;
            _setWorkingDirectory(path);
        }

        public string ReadLine(bool echo = true, bool addToHistory = true)
        {
            ThrowIfCancellationRequested();
            if (_readLine == null) throw new InvalidOperationException("Interactive terminal input is unavailable.");
            return _readLine(echo, addToHistory).GetAwaiter().GetResult();
        }

        public int ExecuteCommand(string[] args)
        {
            ThrowIfCancellationRequested();
            if (_executeCommand == null) throw new InvalidOperationException("Nested command execution is unavailable.");
            return _executeCommand(args);
        }

        public void Write(string value) { ThrowIfCancellationRequested(); WriteBytes(StandardOutput, value); }
        public void WriteError(string value) { ThrowIfCancellationRequested(); WriteBytes(StandardError, value); }

        private static void WriteBytes(Stream stream, string value)
        {
            byte[] data = global::System.Text.Encoding.UTF8.GetBytes(value);
            stream.Write(data, 0, data.Length);
            stream.Flush();
        }
    }
}