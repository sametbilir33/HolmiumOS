
namespace HolmiumOS.Terminal
{
    public class TerminalInput
    {
        private const int MaxHistoryEntries = 128;

        private readonly object _lock = new object();
        private readonly List<string> _history = new List<string>();
        private string _currentLine = "";
        private int _cursorPosition;
        private int _historyIndex = -1;
        private string _historyDraft = "";
        private TaskCompletionSource<string>? _activeReader;
        private bool _echoInput = true;
        private bool _recordHistory = true;

        public string CurrentLine { get { lock (_lock) return _currentLine; } }
        public int CursorPosition { get { lock (_lock) return _cursorPosition; } }
        public bool IsReading { get { lock (_lock) return _activeReader != null; } }
        public IReadOnlyList<string> History { get { lock (_lock) return _history.ToArray(); } }

        public event Action<string, int>? EditorChanged;
        public event Action<string>? LineSubmitted;

        public bool IsEchoEnabled { get { lock (_lock) return _echoInput; } }
        public string DisplayLine { get { lock (_lock) return _echoInput ? _currentLine : new string('*', _currentLine.Length); } }

        public Task<string> ReadLineAsync(bool echo = true, bool addToHistory = true)
        {
            Task<string> task;

            lock (_lock)
            {
                if (_activeReader != null)
                    throw new InvalidOperationException("A terminal line read is already active.");

                _currentLine = "";
                _cursorPosition = 0;
                _historyIndex = -1;
                _historyDraft = "";
                _echoInput = echo;
                _recordHistory = addToHistory;
                _activeReader = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                EditorChanged?.Invoke(_currentLine, _cursorPosition);
                task = _activeReader.Task;
            }

            return CompleteReadAsync(task);
        }

        public bool InterruptRead()
        {
            TaskCompletionSource<string>? reader;

            lock (_lock)
            {
                reader = _activeReader;
                if (reader == null) return false;

                _activeReader = null;
                _currentLine = "";
                _cursorPosition = 0;
                _historyIndex = -1;
                _historyDraft = "";
                _echoInput = true;
                _recordHistory = true;
            }

            EditorChanged?.Invoke("", 0);
            reader.TrySetResult("");
            return true;
        }

        private async Task<string> CompleteReadAsync(Task<string> task)
        {
            try { return await task; }
            finally
            {
                lock (_lock)
                {
                    _echoInput = true;
                    _recordHistory = true;
                }

                EditorChanged?.Invoke(CurrentLine, CursorPosition);
            }
        }

        public async Task<string> ReadLineAsync(bool echo, bool addToHistory, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task<string> task = ReadLineAsync(echo, addToHistory);
            using CancellationTokenRegistration registration = cancellationToken.Register(() => InterruptRead());
            string result = await task;
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }

        public void CancelRead()
        {
            TaskCompletionSource<string>? reader;

            lock (_lock)
            {
                reader = _activeReader;
                _activeReader = null;
                _currentLine = "";
                _cursorPosition = 0;
                _historyIndex = -1;
                _historyDraft = "";
                _echoInput = true;
                _recordHistory = true;
            }

            reader?.TrySetCanceled();
            EditorChanged?.Invoke("", 0);
        }

        public void ProcessCharacter(char character)
        {
            if (character == '\0' || char.IsControl(character))
                return;

            string line;
            int cursor;

            lock (_lock)
            {
                if (_activeReader == null)
                    return;

                _currentLine = _currentLine.Insert(_cursorPosition, character.ToString());
                _cursorPosition++;
                _historyIndex = -1;

                line = _currentLine;
                cursor = _cursorPosition;
            }

            EditorChanged?.Invoke(line, cursor);
        }

        public void ProcessKey(TerminalKey key)
        {
            string line;
            int cursor;
            string? submitted = null;
            TaskCompletionSource<string>? reader = null;

            lock (_lock)
            {
                if (_activeReader == null)
                    return;

                switch (key)
                {
                    case TerminalKey.Left:
                        _cursorPosition = Math.Max(0, _cursorPosition - 1);
                        break;

                    case TerminalKey.Right:
                        _cursorPosition = Math.Min(_currentLine.Length, _cursorPosition + 1);
                        break;

                    case TerminalKey.Home:
                        _cursorPosition = 0;
                        break;

                    case TerminalKey.End:
                        _cursorPosition = _currentLine.Length;
                        break;

                    case TerminalKey.Backspace:
                        if (_cursorPosition > 0)
                        {
                            _currentLine = _currentLine.Remove(_cursorPosition - 1, 1);
                            _cursorPosition--;
                            _historyIndex = -1;
                        }
                        break;

                    case TerminalKey.Delete:
                        if (_cursorPosition < _currentLine.Length)
                        {
                            _currentLine = _currentLine.Remove(_cursorPosition, 1);
                            _historyIndex = -1;
                        }
                        break;

                    case TerminalKey.Up:
                        NavigateHistory(-1);
                        break;

                    case TerminalKey.Down:
                        NavigateHistory(1);
                        break;

                    case TerminalKey.Enter:
                        submitted = _currentLine;
                        reader = _activeReader;
                        _activeReader = null;

                        if (_recordHistory && !string.IsNullOrWhiteSpace(submitted) && (_history.Count == 0 || _history[_history.Count - 1] != submitted))
                        {
                            _history.Add(submitted);

                            if (_history.Count > MaxHistoryEntries)
                                _history.RemoveAt(0);
                        }

                        _currentLine = "";
                        _cursorPosition = 0;
                        _historyIndex = -1;
                        _historyDraft = "";
                        break;
                }

                line = _currentLine;
                cursor = _cursorPosition;
            }

            EditorChanged?.Invoke(line, cursor);

            if (submitted != null)
            {
                LineSubmitted?.Invoke(submitted);
                reader?.TrySetResult(submitted);
            }
        }

        private void NavigateHistory(int direction)
        {
            if (_history.Count == 0)
                return;

            if (_historyIndex == -1 && direction < 0)
            {
                _historyDraft = _currentLine;
                _historyIndex = _history.Count;
            }

            int nextIndex = _historyIndex + direction;
            nextIndex = Math.Clamp(nextIndex, 0, _history.Count);

            if (nextIndex == _historyIndex)
                return;

            _historyIndex = nextIndex;
            _currentLine = _historyIndex == _history.Count ? _historyDraft : _history[_historyIndex];
            _cursorPosition = _currentLine.Length;
        }

        public void ClearHistory()
        {
            lock (_lock)
            {
                _history.Clear();
                _historyIndex = -1;
                _historyDraft = "";
            }
        }
    }
}