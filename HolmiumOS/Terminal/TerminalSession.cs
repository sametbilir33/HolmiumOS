using System.Threading;

namespace HolmiumOS.Terminal
{
    public class TerminalSession
    {
        public Guid Id { get; } = Guid.NewGuid();
        public TerminalBuffer Buffer { get; }
        public TerminalInput Input { get; }

        public TerminalColor ForegroundColor { get; set; } = TerminalColor.Gray;
        public TerminalColor BackgroundColor { get; set; } = TerminalColor.Black;
        public bool IsActive { get; private set; } = true;
        public string WorkingDirectory { get; set; } = System.UserManager.HomeDirectory;
        public event Action<TerminalSession>? Changed;
        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();
        public EnvironmentVariables EnvironmentVariables { get; } = new EnvironmentVariables();
        public CancellationToken CancellationToken => _cancellation.Token;
        public int LastExitCode { get; set; }
        public TerminalSession(int width = 80, int height = 25)
        {
            Buffer = new TerminalBuffer(width, height);
            Input = new TerminalInput();

            Input.EditorChanged += (_, _) => Changed?.Invoke(this);
            Input.LineSubmitted += line =>
            {
                if (Input.IsEchoEnabled)
                    Buffer.Write(line, ForegroundColor, BackgroundColor);
                Buffer.Write('\n', ForegroundColor, BackgroundColor);
                Changed?.Invoke(this);
            };
        }

        public void Write(string text)
        {
            if (!IsActive || text == null)
                return;

            Buffer.Write(text, ForegroundColor, BackgroundColor);
            Changed?.Invoke(this);
        }

        public void WriteLine(string text = "") => Write(text + "\n");

        public void Clear()
        {
            Buffer.Clear(ForegroundColor, BackgroundColor);
            Changed?.Invoke(this);
        }

        public void Resize(int width, int height)
        {
            Buffer.Resize(width, height);
            Changed?.Invoke(this);
        }

        public void SetCursorPosition(int left, int top)
        {
            Buffer.SetCursorPosition(left, top);
            Changed?.Invoke(this);
        }

        public void MoveCursor(int horizontal, int vertical)
        {
            Buffer.MoveCursor(horizontal, vertical);
            Changed?.Invoke(this);
        }

        public void ScrollView(int lines)
        {
            Buffer.ScrollView(lines);
            Changed?.Invoke(this);
        }

        public void ScrollToBottom()
        {
            Buffer.ScrollToBottom();
            Changed?.Invoke(this);
        }

        public void DrawFrame(char[,] characters, TerminalColor[,] colors)
        {
            if (!IsActive || characters == null || colors == null) return;
            int height = Math.Min(Buffer.Height, characters.GetLength(0));
            int width = Math.Min(Buffer.Width, characters.GetLength(1));
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    Buffer.SetCell(x, y, characters[y, x], colors[y, x], TerminalColor.Black);
            Changed?.Invoke(this);
        }

        public void ProcessCharacter(char character)
        {
            if (IsActive)
                Input.ProcessCharacter(character);
        }

        public void ProcessKey(TerminalKey key)
        {
            if (IsActive)
                Input.ProcessKey(key);
        }

        public bool InterruptInput()
        {
            if (!IsActive || !Input.InterruptRead()) return false;
            WriteLine("^C");
            return true;
        }

        public void Close()
        {
            if (!IsActive)
                return;

            IsActive = false;
            _cancellation.Cancel();
            Input.CancelRead();
        }
    }
}