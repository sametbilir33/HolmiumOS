using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class ProgressBar : Control
    {
        private int _value = 0;

        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Max(0, Math.Min(100, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    _cacheDirty = true;
                }
            }
        }

        private Color _barColor = Color.FromArgb(53, 132, 228);
        public Color BarColor
        {
            get => _barColor;
            set
            {
                if (_barColor != value)
                {
                    _barColor = value;
                    _cacheDirty = true;
                }
            }
        }

        private Color _backgroundColor = Color.FromArgb(48, 48, 52);
        public Color BackgroundColor
        {
            get => _backgroundColor;
            set
            {
                if (_backgroundColor != value)
                {
                    _backgroundColor = value;
                    _cacheDirty = true;
                }
            }
        }

        private const float CornerRadius = 6f;
        private const float BarRadius = 4f;
        private const int InnerPadding = 2;

        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);

        private Canvas? _barCache;
        private int _lastWidth;
        private int _lastHeight;

        public ProgressBar(int x, int y, int width, int height) : base(x, y, width, height)
        {
            _lastWidth = width;
            _lastHeight = height;
        }

        public override void Invalidate()
        {
            _lastWidth = -1;
            base.Invalidate();
        }

        private void RebuildCache()
        {
            if (_barCache == null || _barCache.Width != Width || _barCache.Height != Height)
                _barCache = new Canvas(Width, Height);

            _barCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);

            ControlVisuals.FillRoundedRectAA(_barCache, _backgroundColor, 0, 0, Width, Height, effRadius);

            int innerWidth = Width - InnerPadding * 2 - 2;
            int innerHeight = Height - InnerPadding * 2 - 2;

            if (innerWidth > 0 && innerHeight > 0 && _value > 0)
            {
                int progressWidth = innerWidth * _value / 100;
                if (progressWidth > 0)
                {
                    float fillRadius = Math.Min(BarRadius, Math.Min(progressWidth, innerHeight) / 2f);
                    ControlVisuals.FillRoundedRectAA(
                        _barCache,
                        _barColor,
                        InnerPadding + 1,
                        InnerPadding + 1,
                        progressWidth,
                        innerHeight,
                        fillRadius);
                }
            }

            ControlVisuals.DrawRoundedOutlineAA(_barCache, BorderColor, 0, 0, Width, Height, effRadius);

            _lastWidth = Width;
            _lastHeight = Height;
            _cacheDirty = false;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            if (_cacheDirty || _barCache == null || _lastWidth != Width || _lastHeight != Height)
                RebuildCache();

            if (_barCache != null)
                canvas.DrawCanvas(_barCache, X, Y);
        }

        public override void Click()
        {
            Focused = true;
        }
    }
}