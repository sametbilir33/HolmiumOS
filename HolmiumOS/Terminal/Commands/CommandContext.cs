using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands
{
    public sealed class CommandContext
    {
        public Stream StandardInput { get; }
        public Stream StandardOutput { get; }
        public Stream StandardError { get; }
        public string WorkingDirectory { get; private set; }
        private readonly Action? _clearScreen;
        public void ClearScreen() => _clearScreen?.Invoke();
        private readonly Action<string> _setWorkingDirectory;

        public CommandContext(Stream standardInput, Stream standardOutput, Stream standardError, string workingDirectory, Action<string> setWorkingDirectory, Action? clearScreen = null)
        {
            StandardInput = standardInput ?? throw new ArgumentNullException(nameof(standardInput));
            StandardOutput = standardOutput ?? throw new ArgumentNullException(nameof(standardOutput));
            StandardError = standardError ?? throw new ArgumentNullException(nameof(standardError));
            WorkingDirectory = workingDirectory;
            _setWorkingDirectory = setWorkingDirectory ?? throw new ArgumentNullException(nameof(setWorkingDirectory));
            _clearScreen = clearScreen;
        }

        public string ResolvePath(string path) => FileSystemManager.ResolvePath(path, WorkingDirectory);

        public void SetWorkingDirectory(string path)
        {
            WorkingDirectory = path;
            _setWorkingDirectory(path);
        }

        public void Write(string value) => WriteBytes(StandardOutput, value);
        public void WriteError(string value) => WriteBytes(StandardError, value);

        private static void WriteBytes(Stream stream, string value)
        {
            byte[] data = global::System.Text.Encoding.UTF8.GetBytes(value);
            stream.Write(data, 0, data.Length);
            stream.Flush();
        }
    }
}