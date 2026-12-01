using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class CalendarControl : Control
    {
        private struct DayCell
        {
            public DateTime? Date;
            public bool IsCurrentMonth;
            public Rectangle Bounds;
        }

        private enum HeaderButtonHit { None, Prev, Next }

        private static readonly string[] DayNames = { "Pzt", "Sal", "Car", "Per", "Cum", "Cmt", "Paz" };
        private static readonly string[] MonthNames =
        {
            "Ocak", "Subat", "Mart", "Nisan", "Mayis", "Haziran",
            "Temmuz", "Agustos", "Eylul", "Ekim", "Kasim", "Aralik"
        };

        private readonly List<DayCell> _cells = new List<DayCell>(42);

        private int _displayYear;
        private int _displayMonth;
        private DateTime _selectedDate;
        private int _hoveredCellIndex = -1;
        private HeaderButtonHit _hoveredHeaderBtn = HeaderButtonHit.None;
        private bool _lastLeftDown;
        private int _builtX = int.MinValue;
        private int _builtY = int.MinValue;

        private const int HeaderHeight = 32;
        private const int DayHeaderHeight = 24;
        private const int CellGap = 3;
        private const int Pad = 6;

        private const float OuterRadius = 8f;
        private const float CellRadius = 5f;

        private static readonly Color PanelBg = Color.FromArgb(40, 40, 45);
        private static readonly Color PanelBorder = Color.FromArgb(85, 85, 94);
        private static readonly Color HeaderBg = Color.FromArgb(48, 48, 54);
        private static readonly Color CellNormalBg = Color.FromArgb(54, 54, 60);
        private static readonly Color CellGrayedBg = Color.FromArgb(34, 34, 38);
        private static readonly Color CellHoverBg = Color.FromArgb(68, 68, 76);
        private static readonly Color CellSelectedBg = Color.FromArgb(36, 92, 126);
        private static readonly Color TodayOutline = Color.FromArgb(96, 205, 255);
        private static readonly Color SelectedOutline = Color.FromArgb(145, 224, 255);
        private static readonly Color TextNormal = Color.FromArgb(246, 245, 244);
        private static readonly Color TextGrayed = Color.FromArgb(115, 115, 124);
        private static readonly Color TextHeader = Color.FromArgb(200, 200, 210);

        public Action<DateTime>? DateSelected;
        public Action? DisplayMonthChanged;

        public int DisplayYear => _displayYear;
        public int DisplayMonth => _displayMonth;

        public DateTime SelectedDate
        {
            get => _selectedDate;
            set
            {
                _selectedDate = value.Date;
                _displayYear = _selectedDate.Year;
                _displayMonth = _selectedDate.Month;
                RebuildCells();
                DateSelected?.Invoke(_selectedDate);
                Init.MarkSceneDirty();
            }
        }

        public CalendarControl(int x, int y, int width, int height) : base(x, y, width, height)
        {
            DateTime today = DateTime.Today;
            _displayYear = today.Year;
            _displayMonth = today.Month;
            _selectedDate = today;
            RebuildCells();
        }

        public void SetViewMonth(int year, int month)
        {
            year = Math.Clamp(year, 1, 9999);
            month = Math.Clamp(month, 1, 12);

            _displayYear = year;
            _displayMonth = month;
            RebuildCells();
            DisplayMonthChanged?.Invoke();
            Init.MarkSceneDirty();
        }

        public void GoToDate(DateTime date)
        {
            _selectedDate = date.Date;
            _displayYear = _selectedDate.Year;
            _displayMonth = _selectedDate.Month;
            RebuildCells();
            DateSelected?.Invoke(_selectedDate);
            DisplayMonthChanged?.Invoke();
            Init.MarkSceneDirty();
        }

        public void GoToToday()
        {
            GoToDate(DateTime.Today);
        }

        public void PreviousMonth()
        {
            if (_displayYear <= 1 && _displayMonth <= 1) return;

            if (_displayMonth == 1) SetViewMonth(Math.Max(1, _displayYear - 1), 12);
            else SetViewMonth(_displayYear, _displayMonth - 1);
        }

        public void NextMonth()
        {
            if (_displayYear >= 9999 && _displayMonth >= 12) return;

            if (_displayMonth == 12) SetViewMonth(Math.Min(9999, _displayYear + 1), 1);
            else SetViewMonth(_displayYear, _displayMonth + 1);
        }

        public string GetMonthTitle()
        {
            string mName = (_displayMonth >= 1 && _displayMonth <= 12) ? MonthNames[_displayMonth - 1] : _displayMonth.ToString();
            return $"{mName} {_displayYear:D4}";
        }

        private Rectangle GetHeaderBarBounds()
        {
            return new Rectangle(X + Pad, Y + Pad, Math.Max(0, Width - Pad * 2), Math.Max(0, HeaderHeight - 4));
        }

        private Rectangle GetPrevButtonBounds()
        {
            Rectangle hb = GetHeaderBarBounds();
            int btnW = Math.Min(28, Math.Max(18, hb.Width / 5));
            return new Rectangle(hb.X + 2, hb.Y + 2, btnW, Math.Max(0, hb.Height - 4));
        }

        private Rectangle GetNextButtonBounds()
        {
            Rectangle hb = GetHeaderBarBounds();
            int btnW = Math.Min(28, Math.Max(18, hb.Width / 5));
            return new Rectangle(hb.Right - btnW - 2, hb.Y + 2, btnW, Math.Max(0, hb.Height - 4));
        }

        private HeaderButtonHit HitTestHeaderButton(int mx, int my)
        {
            Rectangle prev = GetPrevButtonBounds();
            if (mx >= prev.X && mx < prev.Right && my >= prev.Y && my < prev.Bottom)
                return HeaderButtonHit.Prev;

            Rectangle next = GetNextButtonBounds();
            if (mx >= next.X && mx < next.Right && my >= next.Y && my < next.Bottom)
                return HeaderButtonHit.Next;

            return HeaderButtonHit.None;
        }

        private static int MondayBasedDayOfWeek(DayOfWeek dow)
        {
            // Pazartesi = 0 ... Pazar = 6
            return ((int)dow + 6) % 7;
        }

        public void RebuildCells()
        {
            _builtX = X;
            _builtY = Y;
            _cells.Clear();

            int gridTop = Y + HeaderHeight + DayHeaderHeight + Pad;
            int gridHeight = Math.Max(42, Height - (HeaderHeight + DayHeaderHeight + Pad * 2));
            int gridWidth = Math.Max(49, Width - Pad * 2);

            int cellW = Math.Max(14, (gridWidth - CellGap * 6) / 7);
            int cellH = Math.Max(14, (gridHeight - CellGap * 5) / 6);

            DateTime firstOfMonth = new DateTime(_displayYear, _displayMonth, 1);
            int leadingDays = MondayBasedDayOfWeek(firstOfMonth.DayOfWeek);

            for (int row = 0; row < 6; row++)
            {
                for (int col = 0; col < 7; col++)
                {
                    int idx = row * 7 + col;
                    long ticks = firstOfMonth.Ticks + (long)(idx - leadingDays) * TimeSpan.TicksPerDay;
                    DateTime? date = ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks
                        ? new DateTime(ticks)
                        : null;
                    int cx = X + Pad + col * (cellW + CellGap);
                    int cy = gridTop + row * (cellH + CellGap);

                    _cells.Add(new DayCell
                    {
                        Date = date,
                        IsCurrentMonth = date.HasValue && date.Value.Year == _displayYear && date.Value.Month == _displayMonth,
                        Bounds = new Rectangle(cx, cy, cellW, cellH)
                    });
                }
            }
        }

        private void EnsureCellsAligned()
        {
            if (_cells.Count != 42 || _builtX != X || _builtY != Y)
                RebuildCells();
        }

        private int HitTestCell(int mx, int my)
        {
            EnsureCellsAligned();

            for (int i = 0; i < _cells.Count; i++)
            {
                if (!_cells[i].Date.HasValue)
                    continue;

                Rectangle r = _cells[i].Bounds;
                if (mx >= r.X && mx < r.X + r.Width && my >= r.Y && my < r.Y + r.Height)
                    return i;
            }
            return -1;
        }

        public void Update()
        {
            if (!Visible) return;

            EnsureCellsAligned();

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool leftDown = MouseManager.LeftButton;
            bool clicked = leftDown && !_lastLeftDown;
            _lastLeftDown = leftDown;

            HeaderButtonHit headerBtn = HitTestHeaderButton(mx, my);
            if (headerBtn != _hoveredHeaderBtn)
            {
                _hoveredHeaderBtn = headerBtn;
                Init.MarkSceneDirty();
            }

            int hover = HitTestCell(mx, my);
            if (hover != _hoveredCellIndex)
            {
                _hoveredCellIndex = hover;
                Init.MarkSceneDirty();
            }

            if (clicked)
            {
                if (headerBtn == HeaderButtonHit.Prev)
                {
                    PreviousMonth();
                    return;
                }
                if (headerBtn == HeaderButtonHit.Next)
                {
                    NextMonth();
                    return;
                }

                if (hover >= 0 && hover < _cells.Count)
                {
                    DayCell cell = _cells[hover];
                    if (cell.Date is not DateTime selectedDate)
                        return;

                    if (!cell.IsCurrentMonth)
                    {
                        _displayYear = selectedDate.Year;
                        _displayMonth = selectedDate.Month;
                    }
                    _selectedDate = selectedDate;
                    RebuildCells();
                    DateSelected?.Invoke(_selectedDate);
                    DisplayMonthChanged?.Invoke();
                    Init.MarkSceneDirty();
                }
            }
        }

        public override void Click()
        {
            EnsureCellsAligned();

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;

            HeaderButtonHit headerBtn = HitTestHeaderButton(mx, my);
            if (headerBtn == HeaderButtonHit.Prev)
            {
                PreviousMonth();
                return;
            }
            if (headerBtn == HeaderButtonHit.Next)
            {
                NextMonth();
                return;
            }

            int hit = HitTestCell(mx, my);
            if (hit >= 0 && hit < _cells.Count)
            {
                DayCell cell = _cells[hit];
                if (cell.Date is not DateTime selectedDate)
                    return;

                _displayYear = selectedDate.Year;
                _displayMonth = selectedDate.Month;
                _selectedDate = selectedDate;
                RebuildCells();
                DateSelected?.Invoke(_selectedDate);
                DisplayMonthChanged?.Invoke();
                Init.MarkSceneDirty();
            }
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            EnsureCellsAligned();

            ControlVisuals.FillRoundedRectAA(canvas, PanelBg, X, Y, Width, Height, OuterRadius);
            ControlVisuals.DrawRoundedOutlineAA(canvas, PanelBorder, X, Y, Width, Height, OuterRadius);

            int fh = ControlVisuals.TextHeight();

            // Ay / Yil Basligi ve Onceki / Sonraki Ay Butonlari
            Rectangle hb = GetHeaderBarBounds();
            ControlVisuals.FillRoundedRectAA(canvas, HeaderBg, hb.X, hb.Y, hb.Width, hb.Height, CellRadius);

            Rectangle prevBtn = GetPrevButtonBounds();
            Rectangle nextBtn = GetNextButtonBounds();

            ControlVisuals.FillRoundedRectAA(canvas, _hoveredHeaderBtn == HeaderButtonHit.Prev ? CellHoverBg : CellNormalBg, prevBtn.X, prevBtn.Y, prevBtn.Width, prevBtn.Height, CellRadius);
            ControlVisuals.FillRoundedRectAA(canvas, _hoveredHeaderBtn == HeaderButtonHit.Next ? CellHoverBg : CellNormalBg, nextBtn.X, nextBtn.Y, nextBtn.Width, nextBtn.Height, CellRadius);

            int arrowY = hb.Y + (hb.Height - fh) / 2;
            ControlVisuals.TextAt(canvas, "<", TextNormal, prevBtn.X + (prevBtn.Width - ControlVisuals.TextWidth("<")) / 2, arrowY);
            ControlVisuals.TextAt(canvas, ">", TextNormal, nextBtn.X + (nextBtn.Width - ControlVisuals.TextWidth(">")) / 2, arrowY);

            string title = GetMonthTitle();
            int titleX = X + (Width - ControlVisuals.TextWidth(title)) / 2;
            int titleY = hb.Y + ((hb.Height - fh) / 2);
            ControlVisuals.TextAt(canvas, title, TextNormal, titleX, titleY);

            // Haftanin Gunleri
            int dayHeaderY = Y + HeaderHeight + 2;
            int gridWidth = Math.Max(49, Width - Pad * 2);
            int cellW = Math.Max(14, (gridWidth - CellGap * 6) / 7);

            for (int col = 0; col < 7; col++)
            {
                int dx = X + Pad + col * (cellW + CellGap);
                int labelX = dx + (cellW - ControlVisuals.TextWidth(DayNames[col])) / 2;
                int labelY = dayHeaderY + (DayHeaderHeight - fh) / 2;
                ControlVisuals.TextAt(canvas, DayNames[col], TextHeader, labelX, labelY);
            }

            // 42 Gun Hucresi
            DateTime today = DateTime.Today;

            for (int i = 0; i < _cells.Count; i++)
            {
                DayCell cell = _cells[i];
                Rectangle r = cell.Bounds;

                bool isSelected = cell.Date.HasValue && cell.Date.Value == _selectedDate;
                bool isToday = cell.Date.HasValue && cell.Date.Value == today;
                bool isHovered = i == _hoveredCellIndex;

                Color fill = cell.IsCurrentMonth
                    ? (isSelected ? CellSelectedBg : (isHovered ? CellHoverBg : CellNormalBg))
                    : (isHovered ? CellHoverBg : CellGrayedBg);

                ControlVisuals.FillRoundedRectAA(canvas, fill, r.X, r.Y, r.Width, r.Height, CellRadius);

                if (isSelected)
                    ControlVisuals.DrawRoundedOutlineAA(canvas, SelectedOutline, r.X, r.Y, r.Width, r.Height, CellRadius);
                else if (isToday)
                    ControlVisuals.DrawRoundedOutlineAA(canvas, TodayOutline, r.X, r.Y, r.Width, r.Height, CellRadius);

                if (!cell.Date.HasValue)
                    continue;

                string dayStr = cell.Date.Value.Day.ToString();
                Color textCol = cell.IsCurrentMonth ? TextNormal : TextGrayed;
                int dayX = r.X + (r.Width - ControlVisuals.TextWidth(dayStr)) / 2;
                int dayY = r.Y + (r.Height - fh) / 2;
                ControlVisuals.TextAt(canvas, dayStr, textCol, dayX, dayY);
            }
        }
    }
}