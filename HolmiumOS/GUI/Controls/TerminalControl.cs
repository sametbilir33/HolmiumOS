using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using HolmiumOS.Terminal;

namespace HolmiumOS.GUI.Controls
{
    public class TerminalControl : Control
    {
        private readonly TerminalSession _session;
        private int _lastBlinkSecond = -1;

        private const int Padding = 10;
        private const int CursorHeight = 4;
        private readonly Window _window;

        public TerminalSession Session => _session;

        public TerminalControl(Window window, int x, int y, int width, int height, TerminalSession session) : base(x, y, width, height)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _session.Changed += OnSessionChanged;
            UpdateBufferSize();
        }

        public override void Invalidate()
        {
            _cacheDirty = true;
            Init.MarkDirtyRect(
                _window.X + X,
                _window.Y + Window.TitleBarHeight + _window.ContentTop + Y,
                Width,
                Height
            );
        }

        private void OnSessionChanged(TerminalSession session)
        {
            Invalidate();
        }

        private static int GetCharacterWidth()
        {
            Font font = FontManager.MonoFont;
            return Math.Max(1, font is TrueTypeFont ttf ? ttf.MeasureString("M", FontManager.MonoFontSize) : font.MeasureString("M"));
        }

        private static int GetLineHeight()
        {
            Font font = FontManager.MonoFont;
            return Math.Max(1, font is TrueTypeFont ttf ? ttf.GetLineHeight(FontManager.MonoFontSize) : font.Height);
        }

        private static Color GetColor(TerminalColor color)
        {
            return color switch
            {
                TerminalColor.Black => Color.FromArgb(0, 0, 0),
                TerminalColor.DarkBlue => Color.FromArgb(0, 0, 128),
                TerminalColor.DarkGreen => Color.FromArgb(0, 128, 0),
                TerminalColor.DarkCyan => Color.FromArgb(0, 128, 128),
                TerminalColor.DarkRed => Color.FromArgb(128, 0, 0),
                TerminalColor.DarkMagenta => Color.FromArgb(128, 0, 128),
                TerminalColor.DarkYellow => Color.FromArgb(128, 128, 0),
                TerminalColor.Gray => Color.FromArgb(192, 192, 192),
                TerminalColor.DarkGray => Color.FromArgb(128, 128, 128),
                TerminalColor.Blue => Color.FromArgb(0, 0, 255),
                TerminalColor.Green => Color.FromArgb(0, 255, 0),
                TerminalColor.Cyan => Color.FromArgb(0, 255, 255),
                TerminalColor.Red => Color.FromArgb(255, 0, 0),
                TerminalColor.Magenta => Color.FromArgb(255, 0, 255),
                TerminalColor.Yellow => Color.FromArgb(255, 255, 0),
                TerminalColor.White => Color.FromArgb(255, 255, 255),
                _ => Color.White
            };
        }

        private void UpdateBufferSize()
        {
            int charWidth = GetCharacterWidth();
            int lineHeight = GetLineHeight();

            int columns = Math.Max(1, (Width - Padding * 2) / charWidth);
            int rows = Math.Max(1, (Height - Padding * 2) / lineHeight);

            if (_session.Buffer.Width != columns || _session.Buffer.Height != rows)
                _session.Resize(columns, rows);
        }

        private static void DrawText(Canvas canvas, string text, Color color, int x, int y)
        {
            Font font = FontManager.MonoFont;

            if (font is TrueTypeFont ttf)
                canvas.DrawString(text, ttf, FontManager.MonoFontSize, color, x, y);
            else
                canvas.DrawString(text, font, color, x, y);
        }

        private void DrawBuffer(Canvas canvas, int charWidth, int lineHeight)
        {
            TerminalCell[,] cells = _session.Buffer.GetSnapshot();
            int rows = cells.GetLength(0);
            int columns = cells.GetLength(1);

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    TerminalCell cell = cells[row, column];

                    int px = X + Padding + column * charWidth;
                    int py = Y + Padding + row * lineHeight;

                    Color foreground = GetColor(cell.Foreground);
                    Color background = GetColor(cell.Background);

                    canvas.DrawFilledRectangle(background, px, py, charWidth, lineHeight);

                    if (cell.Character != ' ')
                        DrawText(canvas, cell.Character.ToString(), foreground, px, py);
                }
            }
        }

        private void DrawInput(Canvas canvas, int charWidth, int lineHeight)
        {
            if (!_session.Input.IsReading || _session.Buffer.ScrollOffset > 0)
                return;

            string input = _session.Input.DisplayLine;
            int cursorPosition = _session.Input.CursorPosition;

            int column = _session.Buffer.CursorLeft;
            int row = _session.Buffer.CursorTop;

            int startColumn = column;
            int startRow = row;

            Color foreground = GetColor(_session.ForegroundColor);
            Color background = GetColor(_session.BackgroundColor);

            for (int i = 0; i < input.Length; i++)
            {
                if (column >= _session.Buffer.Width)
                {
                    column = 0;
                    row++;
                }

                if (row >= _session.Buffer.Height)
                    break;

                int px = X + Padding + column * charWidth;
                int py = Y + Padding + row * lineHeight;

                canvas.DrawFilledRectangle(background, px, py, charWidth, lineHeight);
                DrawText(canvas, input[i].ToString(), foreground, px, py);

                column++;
            }

            column = startColumn;
            row = startRow;

            for (int i = 0; i < cursorPosition; i++)
            {
                column++;

                if (column >= _session.Buffer.Width)
                {
                    column = 0;
                    row++;
                }
            }

            if (column >= _session.Buffer.Width)
            {
                column = 0;
                row++;
            }

            if (row >= _session.Buffer.Height)
                return;

            if (Focused && DateTime.Now.Second % 2 == 0)
            {
                int cursorX = X + Padding + column * charWidth;
                int cursorY = Y + Padding + row * lineHeight + lineHeight - CursorHeight - 1;

                canvas.DrawFilledRectangle(foreground, cursorX, cursorY, Math.Max(2, charWidth - 1), CursorHeight);
            }
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0)
                return;

            UpdateBufferSize();

            int charWidth = GetCharacterWidth();
            int lineHeight = GetLineHeight();

            canvas.DrawFilledRectangle(GetColor(_session.BackgroundColor), X, Y, Width, Height);

            DrawBuffer(canvas, charWidth, lineHeight);
            DrawInput(canvas, charWidth, lineHeight);
        }

        public void UpdateBlink()
        {
            int currentSecond = DateTime.Now.Second;

            if (_lastBlinkSecond != currentSecond)
            {
                _lastBlinkSecond = currentSecond;
                Invalidate();
            }
        }

        public override void Click()
        {
            Focused = true;
            _session.ScrollToBottom();
            Invalidate();
        }

        public override void ClickAt(int mouseX, int mouseY)
        {
            Click();
        }

        public void Detach()
        {
            _session.Changed -= OnSessionChanged;
        }
    }
}