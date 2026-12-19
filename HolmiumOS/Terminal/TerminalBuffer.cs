namespace HolmiumOS.Terminal
{
    public class TerminalBuffer
    {
        private readonly object _lock = new object();
        private TerminalCell[,] _cells;
        private readonly List<TerminalCell[]> _scrollback = new List<TerminalCell[]>();
        private int _scrollOffset;
        private const int DefaultScrollbackLimit = 1000;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public int CursorLeft { get; private set; }
        public int CursorTop { get; private set; }
        public int ScrollbackLimit { get; set; } = DefaultScrollbackLimit;
        public int ScrollbackLineCount { get { lock (_lock) return _scrollback.Count; } }
        public int ScrollOffset { get { lock (_lock) return _scrollOffset; } }
        public bool CursorVisible { get; set; } = true;

        public TerminalBuffer(int width = 80, int height = 25)
        {
            Width = Math.Max(1, width);
            Height = Math.Max(1, height);
            _cells = new TerminalCell[Height, Width];
            Clear();
        }

        public TerminalCell GetCell(int x, int y)
        {
            lock (_lock)
            {
                if (x < 0 || x >= Width || y < 0 || y >= Height)
                    return TerminalCell.Empty;

                int row = _scrollback.Count - _scrollOffset + y;

                if (row < 0)
                    return TerminalCell.Empty;

                if (row < _scrollback.Count)
                    return _scrollback[row][x];

                row -= _scrollback.Count;

                return row < Height ? _cells[row, x] : TerminalCell.Empty;
            }
        }

        public void SetCell(int x, int y, char character, TerminalColor foreground, TerminalColor background)
        {
            lock (_lock)
            {
                if (x < 0 || x >= Width || y < 0 || y >= Height) return;
                _cells[y, x] = new TerminalCell(character, foreground, background);
            }
        }

        public TerminalCell[,] GetSnapshot()
        {
            lock (_lock)
            {
                TerminalCell[,] snapshot = new TerminalCell[Height, Width];
                int start = _scrollback.Count - _scrollOffset;

                for (int y = 0; y < Height; y++)
                {
                    int row = start + y;

                    for (int x = 0; x < Width; x++)
                    {
                        if (row < 0)
                            snapshot[y, x] = TerminalCell.Empty;
                        else if (row < _scrollback.Count)
                            snapshot[y, x] = _scrollback[row][x];
                        else
                        {
                            int visibleRow = row - _scrollback.Count;
                            snapshot[y, x] = visibleRow < Height ? _cells[visibleRow, x] : TerminalCell.Empty;
                        }
                    }
                }

                return snapshot;
            }
        }

        public void Write(char character, TerminalColor foreground, TerminalColor background)
        {
            lock (_lock)
                WriteCore(character, foreground, background);
        }

        public void Write(string text, TerminalColor foreground, TerminalColor background)
        {
            if (text == null)
                return;

            lock (_lock)
                foreach (char character in text)
                    WriteCore(character, foreground, background);
        }

        private void WriteCore(char character, TerminalColor foreground, TerminalColor background)
        {
            if (character == '\r')
            {
                CursorLeft = 0;
                return;
            }

            if (character == '\n')
            {
                NewLine();
                _scrollOffset = 0;
                return;
            }

            if (character == '\b')
            {
                BackspaceCore(foreground, background);
                return;
            }

            if (character == '\t')
            {
                int spaces = 4 - (CursorLeft % 4);
                for (int i = 0; i < spaces; i++)
                    WriteCore(' ', foreground, background);
                return;
            }

            if (char.IsControl(character))
                return;

            _cells[CursorTop, CursorLeft] = new TerminalCell(character, foreground, background);
            CursorLeft++;

            if (CursorLeft >= Width)
                NewLine();

            _scrollOffset = 0;
        }

        private void BackspaceCore(TerminalColor foreground, TerminalColor background)
        {
            if (CursorLeft > 0)
                CursorLeft--;
            else if (CursorTop > 0)
            {
                CursorTop--;
                CursorLeft = Width - 1;
            }
            else
                return;

            _cells[CursorTop, CursorLeft] = new TerminalCell(' ', foreground, background);
            _scrollOffset = 0;
        }

        private void NewLine()
        {
            CursorLeft = 0;

            if (CursorTop < Height - 1)
            {
                CursorTop++;
                return;
            }

            TerminalCell[] oldLine = new TerminalCell[Width];

            for (int x = 0; x < Width; x++)
                oldLine[x] = _cells[0, x];

            _scrollback.Add(oldLine);

            while (_scrollback.Count > Math.Max(0, ScrollbackLimit))
                _scrollback.RemoveAt(0);

            for (int y = 0; y < Height - 1; y++)
                for (int x = 0; x < Width; x++)
                    _cells[y, x] = _cells[y + 1, x];

            for (int x = 0; x < Width; x++)
                _cells[Height - 1, x] = TerminalCell.Empty;

            CursorTop = Height - 1;
            _scrollOffset = 0;
        }

        public void SetCursorPosition(int left, int top)
        {
            lock (_lock)
            {
                CursorLeft = Math.Clamp(left, 0, Width - 1);
                CursorTop = Math.Clamp(top, 0, Height - 1);
                _scrollOffset = 0;
            }
        }

        public void MoveCursor(int horizontal, int vertical)
        {
            lock (_lock)
            {
                CursorLeft = Math.Clamp(CursorLeft + horizontal, 0, Width - 1);
                CursorTop = Math.Clamp(CursorTop + vertical, 0, Height - 1);
                _scrollOffset = 0;
            }
        }

        public void MoveCursorUp(int lines = 1) => MoveCursor(0, -Math.Abs(lines));
        public void MoveCursorDown(int lines = 1) => MoveCursor(0, Math.Abs(lines));
        public void MoveCursorLeft(int columns = 1) => MoveCursor(-Math.Abs(columns), 0);
        public void MoveCursorRight(int columns = 1) => MoveCursor(Math.Abs(columns), 0);
        public void MoveCursorHome() => SetCursorPosition(0, CursorTop);
        public void MoveCursorToLineEnd() => SetCursorPosition(Width - 1, CursorTop);

        public void ScrollView(int lines)
        {
            lock (_lock)
                _scrollOffset = Math.Clamp(_scrollOffset + lines, 0, _scrollback.Count);
        }

        public void ScrollToBottom()
        {
            lock (_lock)
                _scrollOffset = 0;
        }

        public void ClearScrollback()
        {
            lock (_lock)
            {
                _scrollback.Clear();
                _scrollOffset = 0;
            }
        }

        public void Clear(TerminalColor foreground = TerminalColor.Gray, TerminalColor background = TerminalColor.Black)
        {
            lock (_lock)
            {
                _scrollback.Clear();
                _scrollOffset = 0;

                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                        _cells[y, x] = new TerminalCell(' ', foreground, background);

                CursorLeft = 0;
                CursorTop = 0;
            }
        }

        public void Resize(int width, int height)
        {
            width = Math.Max(1, width);
            height = Math.Max(1, height);

            lock (_lock)
            {
                if (width == Width && height == Height)
                    return;

                int oldWidth = Width;
                int oldHeight = Height;
                int removedRows = Math.Max(0, oldHeight - height);
                int startRow = removedRows;

                for (int y = 0; y < removedRows; y++)
                {
                    TerminalCell[] oldLine = new TerminalCell[oldWidth];

                    for (int x = 0; x < oldWidth; x++)
                        oldLine[x] = _cells[y, x];

                    _scrollback.Add(oldLine);
                }

                TerminalCell[,] resized = new TerminalCell[height, width];
                int preservedRows = Math.Min(oldHeight, height);
                int rowOffset = Math.Max(0, height - oldHeight);

                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        resized[y, x] = TerminalCell.Empty;

                for (int y = 0; y < preservedRows; y++)
                    for (int x = 0; x < Math.Min(oldWidth, width); x++)
                        resized[y + rowOffset, x] = _cells[startRow + y, x];

                for (int i = 0; i < _scrollback.Count; i++)
                {
                    TerminalCell[] resizedLine = new TerminalCell[width];

                    for (int x = 0; x < width; x++)
                        resizedLine[x] = x < _scrollback[i].Length ? _scrollback[i][x] : TerminalCell.Empty;

                    _scrollback[i] = resizedLine;
                }

                _cells = resized;
                Width = width;
                Height = height;
                CursorLeft = Math.Clamp(CursorLeft, 0, Width - 1);
                CursorTop = Math.Clamp(CursorTop - startRow + rowOffset, 0, Height - 1);
                _scrollOffset = 0;

                while (_scrollback.Count > Math.Max(0, ScrollbackLimit))
                    _scrollback.RemoveAt(0);
            }
        }
    }
}