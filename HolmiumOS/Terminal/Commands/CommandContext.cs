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
        private readonly Func<string, int>? _executeShellLine;

        public CommandContext(Stream standardInput, Stream standardOutput, Stream standardError, string workingDirectory, Action<string> setWorkingDirectory, Action? clearScreen = null, Func<bool, bool, Task<string>>? readLine = null, Func<string[], int>? executeCommand = null, Action? closeTerminal = null, CancellationToken cancellationToken = default, EnvironmentVariables? environmentVariables = null, TerminalSession? session = null, Func<string, int>? executeShellLine = null)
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
            _executeShellLine = executeShellLine;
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

        public int ExecuteShellLine(string line)
        {
            ThrowIfCancellationRequested();
            if (_executeShellLine == null) throw new InvalidOperationException("Shell line execution is unavailable.");
            return _executeShellLine(line);
        }

        public void Write(string value) { ThrowIfCancellationRequested(); WriteBytes(StandardOutput, value); }
        public void WriteError(string value) { ThrowIfCancellationRequested(); WriteBytes(StandardError, value); }

        private static void WriteBytes(Stream stream, string value)
        {
            byte[] data = global::System.Text.Encoding.UTF8.GetBytes(value);
            stream.Write(data, 0, data.Length);
            stream.Flush();
        }

        public CommandContext WithStreams(
            Stream? standardInput = null,
            Stream? standardOutput = null,
            Stream? standardError = null,
            bool isolateWorkingDirectory = true)
        {
            string localWorkingDirectory = WorkingDirectory;
            Action<string> setDir = isolateWorkingDirectory
                ? dir => localWorkingDirectory = dir
                : SetWorkingDirectory;

            return new CommandContext(
                standardInput: standardInput ?? StandardInput,
                standardOutput: standardOutput ?? StandardOutput,
                standardError: standardError ?? StandardError,
                workingDirectory: localWorkingDirectory,
                setWorkingDirectory: setDir,
                clearScreen: null,
                readLine: _readLine,
                executeCommand: _executeCommand,
                closeTerminal: null,
                cancellationToken: CancellationToken,
                environmentVariables: EnvironmentVariables,
                session: Session,
                executeShellLine: _executeShellLine);
        }
    }
}