using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class GroupBox : Control
    {
        public string Title;
        public Color BorderColor { get; set; } = ControlVisuals.Border;
        public Color TitleColor { get; set; } = ControlVisuals.Text;
        public Color? BackColor { get; set; } = null;

        private readonly List<Control> _children = new List<Control>();
        public IReadOnlyList<Control> Children => _children;

        private const int TitleOffsetX = 12;
        private const int TitleGap = 6;
        private const float CornerRadius = 8f;

        private Canvas? _groupCache;
        private int _lastWidth;
        private int _lastHeight;
        private string? _lastTitle;
        private int _lastBorderArgb;
        private int _lastBackArgb;
        private bool _lastHasBack;

        public GroupBox(string title, int x, int y, int width, int height)
            : base(x, y, width, height)
        {
            Title = title ?? "";
            _lastWidth = width;
            _lastHeight = height;
        }

        public void AddControl(Control child)
        {
            if (child == null) return;
            _children.Add(child);
        }

        public override void Invalidate()
        {
            _lastWidth = -1;
            foreach (Control child in _children)
                child.Invalidate();
            base.Invalidate();
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            base.UpdateInput(mouseX, mouseY, leftDown);

            foreach (Control child in _children)
            {
                if (!child.Visible) continue;
                int ox = child.X;
                int oy = child.Y;
                child.X = X + ox;
                child.Y = Y + oy;
                child.UpdateInput(mouseX, mouseY, leftDown);
                if (child is Splitter)
                {
                    child.X -= X;
                    child.Y -= Y;
                }
                else
                {
                    child.X = ox;
                    child.Y = oy;
                }
            }
        }

        private void RebuildCache()
        {
            if (_groupCache == null || _groupCache.Width != Width || _groupCache.Height != Height)
                _groupCache = new Canvas(Width, Height);

            _groupCache.Clear(Color.Transparent);

            int textH = ControlVisuals.TextHeight();
            string label = Title ?? "";
            int titleW = string.IsNullOrEmpty(label) ? 0 : ControlVisuals.TextWidth(label);

            int boxTop = string.IsNullOrEmpty(label) ? 0 : Math.Max(0, textH / 2);
            int boxH = Math.Max(1, Height - boxTop);
            float effRadius = Math.Min(CornerRadius, Math.Min(Width, boxH) / 2f);

            if (BackColor.HasValue)
                ControlVisuals.FillRoundedRectAA(_groupCache, BackColor.Value, 0, boxTop, Width, boxH, effRadius);

            ControlVisuals.DrawRoundedOutlineAA(_groupCache, BorderColor, 0, boxTop, Width, boxH, effRadius);

            if (!string.IsNullOrEmpty(label) && Width > TitleOffsetX * 2)
            {
                int cutX = TitleOffsetX - TitleGap;
                int cutW = Math.Min(Width - cutX - 2, titleW + TitleGap * 2);
                if (cutW > 0 && BackColor.HasValue)
                    _groupCache.DrawFilledRectangle(BackColor.Value, cutX, boxTop, cutW, 2);

                int availableLabelW = Math.Max(0, Width - TitleOffsetX * 2);
                string clippedTitle = ControlVisuals.Ellipsis(label, availableLabelW);
                ControlVisuals.TextAt(_groupCache, clippedTitle, TitleColor, TitleOffsetX, 0);
            }

            _lastWidth = Width;
            _lastHeight = Height;
            _lastTitle = Title;
            _lastBorderArgb = BorderColor.ToArgb();
            _lastHasBack = BackColor.HasValue;
            _lastBackArgb = BackColor?.ToArgb() ?? 0;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            bool needsRebuild = _cacheDirty ||
                _groupCache == null ||
                _lastWidth != Width ||
                _lastHeight != Height ||
                _lastTitle != Title ||
                _lastBorderArgb != BorderColor.ToArgb() ||
                _lastHasBack != BackColor.HasValue ||
                _lastBackArgb != (BackColor?.ToArgb() ?? 0);

            if (needsRebuild)
            {
                RebuildCache();
                _cacheDirty = false;
            }

            if (_groupCache != null)
                canvas.DrawCanvas(_groupCache, X, Y);

            foreach (Control child in _children)
            {
                if (!child.Visible) continue;
                int ox = child.X;
                int oy = child.Y;
                child.X = X + ox;
                child.Y = Y + oy;
                child.Draw(canvas);
                child.X = ox;
                child.Y = oy;
            }
        }

        public override void Click()
        {
            Focused = true;
        }
    }
}