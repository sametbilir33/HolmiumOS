using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public sealed class LineGraph : Control
    {
        private const int MaxSamples = 60;
        private readonly List<int> _values = new List<int>();
        private readonly Color _background = Color.FromArgb(32, 32, 37);
        private readonly Color _grid = Color.FromArgb(65, 65, 73);
        private readonly Color _line = Color.FromArgb(53, 152, 235);
        private readonly Color _point = Color.FromArgb(125, 195, 255);

        public IReadOnlyList<int> Values => _values;

        public LineGraph(int x, int y, int width, int height) : base(x, y, width, height)
        {
        }

        public bool AddSample(int value)
        {
            value = Math.Clamp(value, 0, 100);
            if (_values.Count > 0 && _values[_values.Count - 1] == value)
                return false;
            if (_values.Count >= MaxSamples)
                _values.RemoveAt(0);
            _values.Add(value);
            _cacheDirty = true;
            return true;
        }

        public void Clear()
        {
            if (_values.Count == 0)
                return;
            _values.Clear();
            _cacheDirty = true;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0)
                return;

            canvas.DrawFilledRectangle(_background, X, Y, Width, Height);

            int left = X + 12;
            int right = X + Width - 12;
            int top = Y + 12;
            int bottom = Y + Height - 12;
            int plotWidth = right - left;
            int plotHeight = bottom - top;

            if (plotWidth <= 0 || plotHeight <= 0)
                return;

            for (int i = 0; i <= 4; i++)
            {
                int gridY = top + plotHeight * i / 4;
                canvas.DrawLine(_grid, left, gridY, right, gridY);
            }

            if (_values.Count == 0)
                return;

            if (_values.Count == 1)
            {
                int pointY = bottom - plotHeight * _values[0] / 100;
                canvas.DrawFilledRectangle(_point, left + plotWidth / 2 - 2, pointY - 2, 5, 5);
                return;
            }

            int previousX = left;
            int previousY = bottom - plotHeight * _values[0] / 100;

            for (int i = 1; i < _values.Count; i++)
            {
                int currentX = left + plotWidth * i / (_values.Count - 1);
                int currentY = bottom - plotHeight * _values[i] / 100;
                canvas.DrawLine(_line, previousX, previousY, currentX, currentY);
                canvas.DrawFilledRectangle(_point, currentX - 2, currentY - 2, 4, 4);
                previousX = currentX;
                previousY = currentY;
            }
        }

        public override void Click()
        {
            Focused = true;
        }
    }
}