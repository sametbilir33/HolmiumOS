using System;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class DatePicker : Control
    {
        public const int PopupHeight = 214;
        private const int HeaderHeight = 34;
        private const int WeekdayHeight = 22;
        private const int DayHeight = 25;

        private DateTime _displayMonth;

        public DateTime Value { get; private set; }
        public bool IsOpen { get; private set; }
        public int PopupWidth => Math.Max(280, Width);
        public Action<DateTime>? OnValueChanged;

        public DatePicker(int x, int y, int width = 170) : base(x, y, width, 32)
        {
            Value = DateTime.Now.Date;
            _displayMonth = new DateTime(Value.Year, Value.Month, 1);
        }

        public void SetValue(DateTime value)
        {
            Value = value.Date;
            _displayMonth = new DateTime(Value.Year, Value.Month, 1);
            IsOpen = false;
            OnValueChanged?.Invoke(Value);
            Init.MarkSceneDirty();
        }

        public override bool Contains(int mouseX, int mouseY)
        {
            int bottom = IsOpen ? Y + Height + PopupHeight + 4 : Y + Height;
            int right = IsOpen ? X + PopupWidth : X + Width;
            return mouseX >= X && mouseX <= right && mouseY >= Y && mouseY <= bottom;
        }

        private int _lastMouseX;
        private int _lastMouseY;

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            _lastMouseX = mouseX;
            _lastMouseY = mouseY;
            base.UpdateInput(mouseX, mouseY, leftDown);
        }

        public override void Click()
        {
            int mouseX = _lastMouseX;
            int mouseY = _lastMouseY;

            if (!IsOpen)
            {
                IsOpen = true;
                _displayMonth = new DateTime(Value.Year, Value.Month, 1);
                return;
            }

            int popupY = Y + Height + 4;
            if (mouseY < popupY + HeaderHeight)
            {
                if (mouseX < X + 34)
                {
                    if (_displayMonth.Year > 1 || _displayMonth.Month > 1)
                        _displayMonth = _displayMonth.AddMonths(-1);
                }
                else if (mouseX > X + PopupWidth - 34)
                {
                    if (_displayMonth.Year < 9999 || _displayMonth.Month < 12)
                        _displayMonth = _displayMonth.AddMonths(1);
                }
                else
                {
                    DateTime today = DateTime.Now.AddHours(3).Date;
                    Value = today;
                    _displayMonth = new DateTime(today.Year, today.Month, 1);
                }
                return;
            }

            int daysTop = popupY + HeaderHeight + WeekdayHeight;
            int columnWidth = Math.Max(1, (PopupWidth - 12) / 7);
            int column = (mouseX - (X + 6)) / columnWidth;
            int row = (mouseY - daysTop) / DayHeight;
            int firstDayOffset = ((int)_displayMonth.DayOfWeek + 6) % 7;
            int day = row * 7 + column - firstDayOffset + 1;
            int daysInMonth = DateTime.DaysInMonth(_displayMonth.Year, _displayMonth.Month);

            if (column >= 0 && column < 7 && row >= 0 && row < 6 && day >= 1 && day <= daysInMonth)
            {
                Value = new DateTime(_displayMonth.Year, _displayMonth.Month, day);
                OnValueChanged?.Invoke(Value);
                IsOpen = false;
            }
            else if (mouseY > popupY + PopupHeight)
            {
                IsOpen = false;
            }
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible) return;
            if (IsOpen && !Focused) IsOpen = false;

            ControlVisuals.Box(canvas, X, Y, Width, Height,
                Hovered ? ControlVisuals.SurfaceHover : ControlVisuals.Surface,
                Focused || IsOpen ? ControlVisuals.Accent : ControlVisuals.Border);
            ControlVisuals.TextAt(canvas, $"{Value.Day:D2}.{Value.Month:D2}.{Value.Year}", ControlVisuals.Text,
                X + 10, Y + (Height - ControlVisuals.TextHeight()) / 2);
            DrawCalendarIcon(canvas, X + Width - 24, Y + 9);

            if (IsOpen) DrawPopup(canvas);
        }

        private void DrawPopup(Canvas canvas)
        {
            int popupY = Y + Height + 4;
            int popupWidth = PopupWidth;
            ControlVisuals.Box(canvas, X, popupY, popupWidth, PopupHeight, ControlVisuals.Surface, ControlVisuals.Border, 8f);

            ControlVisuals.TextAt(canvas, "‹", ControlVisuals.Text, X + 13, popupY + 8);
            ControlVisuals.TextAt(canvas, MonthName(_displayMonth.Month) + " " + _displayMonth.Year,
                ControlVisuals.Text, X + (popupWidth - ControlVisuals.TextWidth(MonthName(_displayMonth.Month) + " " + _displayMonth.Year)) / 2,
                popupY + 8);
            ControlVisuals.TextAt(canvas, "›", ControlVisuals.Text, X + popupWidth - 21, popupY + 8);

            string[] dayNames = { "P", "S", "Ç", "P", "C", "C", "P" };
            int columnWidth = Math.Max(1, (popupWidth - 12) / 7);
            for (int column = 0; column < 7; column++)
            {
                int dayX = X + 6 + column * columnWidth;
                int textX = dayX + (columnWidth - ControlVisuals.TextWidth(dayNames[column])) / 2;
                ControlVisuals.TextAt(canvas, dayNames[column], ControlVisuals.Muted, textX, popupY + HeaderHeight + 2);
            }

            int firstDayOffset = ((int)_displayMonth.DayOfWeek + 6) % 7;
            int daysInMonth = DateTime.DaysInMonth(_displayMonth.Year, _displayMonth.Month);
            int daysTop = popupY + HeaderHeight + WeekdayHeight;
            for (int day = 1; day <= daysInMonth; day++)
            {
                int index = firstDayOffset + day - 1;
                int column = index % 7;
                int row = index / 7;
                int dayX = X + 6 + column * columnWidth;
                int dayY = daysTop + row * DayHeight;
                bool selected = Value.Year == _displayMonth.Year && Value.Month == _displayMonth.Month && Value.Day == day;
                if (selected)
                    ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.Accent, dayX + 2, dayY + 1, columnWidth - 4, DayHeight - 3, 5f);

                string dayText = day.ToString();
                int textX = dayX + (columnWidth - ControlVisuals.TextWidth(dayText)) / 2;
                ControlVisuals.TextAt(canvas, dayText, selected ? ControlVisuals.Text : ControlVisuals.Muted, textX, dayY + 4);
            }
        }

        private static void DrawCalendarIcon(Canvas canvas, int x, int y)
        {
            ControlVisuals.DrawRoundedOutlineAA(canvas, ControlVisuals.Muted, x, y, 13, 14, 3f);
            canvas.DrawLine(ControlVisuals.Muted, x, y + 4, x + 12, y + 4);
            canvas.DrawLine(ControlVisuals.Muted, x + 3, y - 2, x + 3, y + 2);
            canvas.DrawLine(ControlVisuals.Muted, x + 9, y - 2, x + 9, y + 2);
        }

        private static string MonthName(int month)
        {
            string[] names = { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
            return names[month - 1];
        }
    }
}
