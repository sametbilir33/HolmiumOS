using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using HolmiumOS.GUI;

namespace HolmiumOS.GUI.Controls
{
    public class ToolTip : Control
    {
        private const int HoverDelayMs = 500;
        private const int HoverMoveTolerance = 3;

        private static object? _hoverTarget;
        private static string? _hoverText;
        private static long _hoverStartedAt;
        private static int _hoverMouseX;
        private static int _hoverMouseY;

        public string Text { get; set; }

        public ToolTip(string text, int x, int y)
            : base(x, y, ControlVisuals.TextWidth(text ?? "") + 18, ControlVisuals.TextHeight() + 12)
        {
            Text = text ?? "";
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible) return;
            ControlVisuals.Box(canvas, X, Y, Width, Height, ControlVisuals.Surface, ControlVisuals.Border, 6f);
            ControlVisuals.TextAt(canvas, Text, ControlVisuals.Text, X + 9, Y + 6);
        }

        public override void Click() { }

        private static string[] _lines = new string[0];
        private static int _bx, _by, _bw, _bh;

        public static bool IsVisible { get; private set; }

        public static void UpdateHover(
            object? target,
            string? text,
            int mouseX,
            int mouseY,
            int screenW,
            int screenH)
        {
            if (target == null || string.IsNullOrWhiteSpace(text))
            {
                _hoverTarget = null;
                _hoverText = null;
                Hide();
                return;
            }

            bool moved =
                Math.Abs(mouseX - _hoverMouseX) > HoverMoveTolerance ||
                Math.Abs(mouseY - _hoverMouseY) > HoverMoveTolerance;

            if (!ReferenceEquals(target, _hoverTarget) ||
                !string.Equals(text, _hoverText, StringComparison.Ordinal) ||
                moved)
            {
                _hoverTarget = target;
                _hoverText = text;
                _hoverMouseX = mouseX;
                _hoverMouseY = mouseY;
                _hoverStartedAt = AnimationTiming.NowMs;
                Hide();
                return;
            }

            if (!IsVisible && AnimationTiming.NowMs - _hoverStartedAt >= HoverDelayMs)
                Show(text, mouseX, mouseY, screenW, screenH);
        }

        public static void Show(string text, int mouseX, int mouseY, int screenW, int screenH)
        {
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }

            if (IsVisible)
                MarkArea();

            _lines = text.Split('\n');
            int maxW = 0;
            for (int i = 0; i < _lines.Length; i++)
                maxW = Math.Max(maxW, ControlVisuals.TextWidth(_lines[i]));

            int lineH = ControlVisuals.TextHeight();
            _bw = maxW + 18;
            _bh = lineH * _lines.Length + 12;

            int cursorH = Math.Max(CursorManager.GetHeight(), 16);
            _bx = mouseX + 12;
            _by = mouseY + cursorH + 2;

            if (_bx + _bw > screenW - 2)
                _bx = screenW - _bw - 2;
            if (_bx < 2)
                _bx = 2;

            if (_by + _bh > screenH - 2)
                _by = mouseY - _bh - 6;
            if (_by < 2)
                _by = 2;

            IsVisible = true;
            MarkArea();
        }

        public static void Hide()
        {
            if (!IsVisible) return;
            MarkArea();
            IsVisible = false;
        }

        private static void MarkArea()
        {
            Init.MarkDirtyRect(_bx - 2, _by - 2, _bw + 8, _bh + 8);
        }

        public static void DrawOverlay(Canvas canvas)
        {
            if (!IsVisible) return;

            ControlVisuals.FillRoundedRectAA(canvas, Color.FromArgb(40, 0, 0, 0), _bx + 3, _by + 4, _bw, _bh, 6f);
            ControlVisuals.FillRoundedRectAA(canvas, Color.FromArgb(40, 0, 0, 0), _bx + 2, _by + 2, _bw, _bh, 6f);

            ControlVisuals.BoxCached(canvas, _bx, _by, _bw, _bh, ControlVisuals.Surface, ControlVisuals.Border, 6f);

            int lineH = ControlVisuals.TextHeight();
            for (int i = 0; i < _lines.Length; i++)
                ControlVisuals.TextAt(canvas, _lines[i], ControlVisuals.Text, _bx + 9, _by + 6 + i * lineH);
        }
    }
}