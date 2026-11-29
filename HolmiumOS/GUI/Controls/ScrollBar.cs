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

        // ---------- AA yardımcıları (Button ile aynı) ----------

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }

        private static Color BlendAlpha(Color src, float coverage)
        {
            float clamped = Clamp01(coverage);
            int alpha = (int)(src.A * clamped);
            if (alpha <= 0) return Color.FromArgb(0, src.R, src.G, src.B);
            return Color.FromArgb(alpha, src.R, src.G, src.B);
        }

        private static void DrawCornerFillAA(Canvas canvas, Color color, float cx, float cy, float radius, int sx, int sy)
        {
            int minX = (int)Math.Floor(sx < 0 ? cx - radius - 1f : cx - 1f);
            int maxX = (int)Math.Ceiling(sx < 0 ? cx + 1f : cx + radius + 1f);
            int minY = (int)Math.Floor(sy < 0 ? cy - radius - 1f : cy - 1f);
            int maxY = (int)Math.Ceiling(sy < 0 ? cy + 1f : cy + radius + 1f);

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = sx < 0 ? (cx - (px + 0.5f)) : ((px + 0.5f) - cx);
                    float dy = sy < 0 ? (cy - (py + 0.5f)) : ((py + 0.5f) - cy);

                    if (dx <= 0f || dy <= 0f) continue;

                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float coverage = Clamp01(radius - dist + 0.5f);

                    Color pt = BlendAlpha(color, coverage);
                    if (pt.A > 0)
                        canvas.DrawPoint(pt, px, py);
                }
            }
        }

        private static void FillRoundedRectAA(Canvas canvas, Color color, int x, int y, int width, int height, float radius)
        {
            if (canvas == null || width <= 0 || height <= 0) return;

            radius = Math.Max(0f, Math.Min(radius, Math.Min(width, height) / 2f));
            if (radius <= 0.5f)
            {
                canvas.DrawFilledRectangle(color, x, y, width, height);
                return;
            }

            int rCeil = (int)Math.Ceiling(radius);

            int midW = width - rCeil * 2;
            if (midW > 0)
                canvas.DrawFilledRectangle(color, x + rCeil, y, midW, height);

            int midH = height - rCeil * 2;
            if (midH > 0)
            {
                canvas.DrawFilledRectangle(color, x, y + rCeil, rCeil, midH);
                canvas.DrawFilledRectangle(color, x + width - rCeil, y + rCeil, rCeil, midH);
            }

            DrawCornerFillAA(canvas, color, x + radius, y + radius, radius, -1, -1);
            DrawCornerFillAA(canvas, color, x + width - radius, y + radius, radius, 1, -1);
            DrawCornerFillAA(canvas, color, x + radius, y + height - radius, radius, -1, 1);
            DrawCornerFillAA(canvas, color, x + width - radius, y + height - radius, radius, 1, 1);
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
            FillRoundedRectAA(c, color, 0, 0, w, h, ThumbRadius);
            return c;
        }

        private void EnsureCaches()
        {
            if (_trackCache == null || _trackW != Width || _trackH != Height)
            {
                _trackCache = new Canvas(Math.Max(1, Width), Math.Max(1, Height));
                _trackCache.Clear(Color.Transparent);
                FillRoundedRectAA(_trackCache, TrackColor, 0, 0, Width, Height, ThumbRadius + 1f);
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