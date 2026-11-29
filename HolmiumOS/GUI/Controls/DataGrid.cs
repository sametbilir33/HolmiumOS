using System;
using System.Collections.Generic;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class DataGrid : Control
    {
        private const int HeaderHeight = 27;
        private const int RowHeight = 26;

        public List<string> Columns { get; } = new List<string>();
        public List<string[]> Rows { get; } = new List<string[]>();
        public int SelectedRow { get; private set; } = -1;
        public Action<int>? OnSelectedRowChanged;

        public DataGrid(int x, int y, int width, int height) : base(x, y, width, height) { }

        public void AddRow(params string[] values) => Rows.Add(values ?? Array.Empty<string>());

        public override void Click()
        {
            int row = ((int)MouseManager.Y - Y - HeaderHeight - 2) / RowHeight;
            if (row < 0 || row >= Rows.Count) return;

            SelectedRow = row;
            OnSelectedRowChanged?.Invoke(row);
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible) return;
            ControlVisuals.Box(canvas, X, Y, Width, Height, ControlVisuals.Surface);

            int columnCount = Math.Max(1, Columns.Count);
            int columnWidth = Width / columnCount;
            ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.SurfaceHover, X + 1, Y + 1, Width - 2, HeaderHeight, 6f);

            for (int column = 0; column < Columns.Count; column++)
            {
                int columnX = X + column * columnWidth;
                ControlVisuals.TextAt(canvas, ControlVisuals.Ellipsis(Columns[column], columnWidth - 12),
                    ControlVisuals.Text, columnX + 6, Y + 6);
                if (column > 0)
                    canvas.DrawLine(ControlVisuals.Border, columnX, Y, columnX, Y + Height - 1);
            }

            for (int row = 0; row < Rows.Count && HeaderHeight + 2 + row * RowHeight < Height - 18; row++)
            {
                int rowY = Y + HeaderHeight + 2 + row * RowHeight;
                if (row == SelectedRow)
                    ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.AccentSoft, X + 3, rowY, Width - 6, RowHeight - 2, 4f);

                string[] values = Rows[row];
                for (int column = 0; column < columnCount && column < values.Length; column++)
                {
                    ControlVisuals.TextAt(canvas, ControlVisuals.Ellipsis(values[column], columnWidth - 12),
                        row == SelectedRow ? ControlVisuals.Text : ControlVisuals.Muted,
                        X + column * columnWidth + 6, rowY + 4);
                }

                canvas.DrawLine(ControlVisuals.Border, X + 5, rowY + RowHeight - 1, X + Width - 6, rowY + RowHeight - 1);
            }
        }
    }
}
