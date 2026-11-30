using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class ScrollBar : Control
    {
        public bool Vertical = true;

        public int Maximum = 100;
        public int ViewportSize = 20;
        public int SmallChange = 1;

        public Action<int>? Changed;

        private int _value;
        public int Value
        {
            get => _value;
            set
            {
                int v = Math.Max(0, Math.Min(value, MaxValue));
                if (v == _value) return;
                _value = v;
                Changed?.Invoke(_value);
            }
        }

        public int MaxValue => Math.Max(0, Maximum - ViewportSize);
        public bool Needed => Maximum > ViewportSize;

        private const int MinThumb = 24;
        private const int ThumbInset = 2;
        private const float ThumbRadius = 4f;

        private static readonly Color TrackColor = Color.FromArgb(35, 35, 39);
        private static readonly Color ThumbColor = Color.FromArgb(85, 85, 94);
        private static readonly Color ThumbHoverColor = Color.FromArgb(110, 110, 120);
        private static readonly Color ThumbDragColor = Color.FromArgb(96, 205, 255);

        private Canvas? _trackCache;
        private int _trackW, _trackH;

        private Canvas? _thumbNormal, _thumbHover, _thumbDrag;
        private int _thumbCacheLen = -1;
        private int _thumbCacheThick = -1;
        private bool _thumbVerticalCached;

        private bool _dragging;
        private int _dragOffset;
        private bool _lastPressed;
        private bool _thumbHovered;

        public ScrollBar(int x, int y, int width, int height, bool vertical = true) : base(x, y, width, height)
        {
            Vertical = vertical;
        }

        // ---------- Geometri ----------

        private int TrackLength => Vertical ? Height : Width;
        private int Thickness => Vertical ? Width : Height;

        private int ThumbLength()
        {
            if (!Needed) return TrackLength;
            int len = (int)((long)TrackLength * ViewportSize / Maximum);
            return Math.Max(MinThumb, Math.Min(len, TrackLength));
        }

        private int ThumbOffset(int thumbLen)
        {
            int range = TrackLength - thumbLen;
            if (range <= 0 || MaxValue <= 0) return 0;
            return (int)((long)range * _value / MaxValue);
        }

        private void GetThumbRect(out int tx, out int ty, out int tw, out int th)
        {
            int len = ThumbLength();
            int off = ThumbOffset(len);

            if (Vertical)
            {
                tx = X + ThumbInset; ty = Y + off;
                tw = Width - ThumbInset * 2; th = len;
            }
            else
            {
                tx = X + off; ty = Y + ThumbInset;
                tw = len; th = Height - ThumbInset * 2;
            }
        }

        public void Update(bool allowInput = true)
        {
            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool pressed = MouseManager.LeftButton;
            bool click = allowInput && pressed && !_lastPressed;
            _lastPressed = pressed;

            if (!Visible || !Needed)
            {
                _dragging = false;
                _thumbHovered = false;
                return;
            }

            GetThumbRect(out int tx, out int ty, out int tw, out int th);
            _thumbHovered = mx >= tx && mx < tx + tw && my >= ty && my < ty + th;

            if (click && Contains(mx, my))
            {
                if (_thumbHovered)
                {
                    _dragging = true;
                    _dragOffset = Vertical ? my - ty : mx - tx;
                }
                else
                {
                    bool before = Vertical ? my < ty : mx < tx;
                    Value += before ? -ViewportSize : ViewportSize;
                }
            }

            if (!pressed)
                _dragging = false;

            if (_dragging)
            {
                int len = ThumbLength();
                int range = TrackLength - len;
                if (range > 0)
                {
                    int pos = (Vertical ? my - Y : mx - X) - _dragOffset;
                    pos = Math.Max(0, Math.Min(pos, range));
                    Value = (int)((long)pos * MaxValue / range);
                }
            }
        }

        // Mouse tekerleği / klavye için
        public void ScrollBy(int lines)
        {
            Value += lines * SmallChange;
        }

        public override void Click() { }

        // ---------- Çizim ----------

        private static Canvas BuildThumb(int w, int h, Color color)
        {
            Canvas c = new Canvas(Math.Max(1, w), Math.Max(1, h));
            c.Clear(Color.Transparent);
            ControlVisuals.FillRoundedRectAA(c, color, 0, 0, w, h, ThumbRadius);
            return c;
        }

        private void EnsureCaches()
        {
            if (_trackCache == null || _trackW != Width || _trackH != Height)
            {
                _trackCache = new Canvas(Math.Max(1, Width), Math.Max(1, Height));
                _trackCache.Clear(Color.Transparent);
                ControlVisuals.FillRoundedRectAA(_trackCache, TrackColor, 0, 0, Width, Height, ThumbRadius + 1f);
                _trackW = Width;
                _trackH = Height;
            }

            int len = ThumbLength();
            int thick = Thickness - ThumbInset * 2;

            if (_thumbNormal == null || _thumbCacheLen != len || _thumbVerticalCached != Vertical || _thumbCacheThick != thick)
            {
                int w = Vertical ? thick : len;
                int h = Vertical ? len : thick;
                _thumbNormal = BuildThumb(w, h, ThumbColor);
                _thumbHover = BuildThumb(w, h, ThumbHoverColor);
                _thumbDrag = BuildThumb(w, h, ThumbDragColor);
                _thumbCacheLen = len;
                _thumbVerticalCached = Vertical;
                _thumbCacheThick = thick;
            }
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            EnsureCaches();

            if (_trackCache != null)
                canvas.DrawCanvas(_trackCache, X, Y);

            if (!Needed) return;

            GetThumbRect(out int tx, out int ty, out _, out _);

            Canvas? thumb = _dragging ? _thumbDrag : _thumbHovered ? _thumbHover : _thumbNormal;
            if (thumb != null)
                canvas.DrawCanvas(thumb, tx, ty);
        }
    }
}