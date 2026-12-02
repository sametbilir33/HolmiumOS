using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class Panel : Control
    {
        public Color BackColor { get; set; } = ControlVisuals.Surface;
        public Color BorderColor { get; set; } = ControlVisuals.Border;
        public bool ShowBorder { get; set; } = true;
        public float CornerRadius { get; set; } = 8f;

        private readonly List<Control> _children = new List<Control>();
        public IReadOnlyList<Control> Children => _children;

        private Canvas? _panelCache;
        private int _lastWidth;
        private int _lastHeight;
        private int _lastBackArgb;
        private int _lastBorderArgb;
        private bool _lastShowBorder;
        private float _lastRadius;

        public Panel(int x, int y, int width, int height)
            : base(x, y, width, height)
        {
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
            if (_panelCache == null || _panelCache.Width != Width || _panelCache.Height != Height)
                _panelCache = new Canvas(Width, Height);

            _panelCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);
            ControlVisuals.FillRoundedRectAA(_panelCache, BackColor, 0, 0, Width, Height, effRadius);

            if (ShowBorder)
                ControlVisuals.DrawRoundedOutlineAA(_panelCache, BorderColor, 0, 0, Width, Height, effRadius);

            _lastWidth = Width;
            _lastHeight = Height;
            _lastBackArgb = BackColor.ToArgb();
            _lastBorderArgb = BorderColor.ToArgb();
            _lastShowBorder = ShowBorder;
            _lastRadius = CornerRadius;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            bool needsRebuild = _cacheDirty ||
                _panelCache == null ||
                _lastWidth != Width ||
                _lastHeight != Height ||
                _lastBackArgb != BackColor.ToArgb() ||
                _lastBorderArgb != BorderColor.ToArgb() ||
                _lastShowBorder != ShowBorder ||
                Math.Abs(_lastRadius - CornerRadius) > 0.001f;

            if (needsRebuild)
            {
                RebuildCache();
                _cacheDirty = false;
            }

            if (_panelCache != null)
                canvas.DrawCanvas(_panelCache, X, Y);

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