using System;
using System.Threading.Tasks;

namespace HolmiumOS.Terminal
{
    public class TerminalConsole
    {
        private readonly TerminalSession _session;

        public TerminalColor ForegroundColor { get => _session.ForegroundColor; set => _session.ForegroundColor = value; }
        public TerminalColor BackgroundColor { get => _session.BackgroundColor; set => _session.BackgroundColor = value; }
        public int CursorLeft => _session.Buffer.CursorLeft;
        public int CursorTop => _session.Buffer.CursorTop;
        public int WindowWidth => _session.Buffer.Width;
        public int WindowHeight => _session.Buffer.Height;
        public int ScrollbackLineCount => _session.Buffer.ScrollbackLineCount;
        public TerminalSession Session => _session;

        public TerminalConsole(TerminalSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        public void Write(string text) => _session.Write(text);
        public void Write(char character) => _session.Write(character.ToString());
        public void WriteLine(string text = "") => _session.WriteLine(text);
        public void Clear() => _session.Clear();
        public void Resize(int width, int height) => _session.Resize(width, height);
        public void SetCursorPosition(int left, int top) => _session.SetCursorPosition(left, top);
        public void MoveCursor(int horizontal, int vertical) => _session.MoveCursor(horizontal, vertical);
        public void ScrollView(int lines) => _session.ScrollView(lines);
        public void ScrollToBottom() => _session.ScrollToBottom();

        public void ResetColor()
        {
            ForegroundColor = TerminalColor.Gray;
            BackgroundColor = TerminalColor.Black;
        }

        public Task<string> ReadLineAsync()
        {
            return _session.Input.ReadLineAsync();
        }
    }
}