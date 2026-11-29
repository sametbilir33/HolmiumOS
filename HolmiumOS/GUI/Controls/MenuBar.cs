using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class MenuBar : Control
    {
        public List<MenuItem> Items = new List<MenuItem>();

        private readonly List<MenuItem> _chain = new List<MenuItem>();
        private MenuItem? _hoverItem;
        private int _hoverTop = -1;
        private bool _lastPressed;
        private int _screenW = 100000;

        private const int ItemHeight = 26;
        private const int SeparatorHeight = 9;
        private const int TopPadding = 10;
        private const int PopupPadX = 12;
        private const int PopupPadY = 4;
        private const int MinPopupWidth = 150;
        private const float PopupRadius = 8f;
        private const float ItemRadius = 5f;

        private static readonly Color BarColor = Color.FromArgb(35, 35, 39);
        private static readonly Color BarBorder = Color.FromArgb(85, 85, 94);
        private static readonly Color PopupColor = Color.FromArgb(45, 45, 50);
        private static readonly Color HoverColor = Color.FromArgb(60, 60, 67);
        private static readonly Color OpenColor = Color.FromArgb(48, 65, 86);
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color DisabledColor = Color.FromArgb(120, 120, 126);
        private static readonly Color ShortcutColor = Color.FromArgb(170, 170, 176);

        private Canvas? _barCache;
        private int _barW, _barH, _barOpenIdx = -2, _barHoverIdx = -2;
        private bool _barDirty = true;

        private class PopupCache
        {
            public Canvas? Canvas;
            public MenuItem? Owner;
            public MenuItem? Highlight;
            public MenuItem? Expanded;
            public int W, H;
        }
        private readonly List<PopupCache> _popupCaches = new List<PopupCache>();

        public bool IsOpen => _chain.Count > 0;

        public MenuBar(int x, int y, int width, int height = 28) : base(x, y, width, height) { }

        public MenuItem AddMenu(MenuItem item)
        {
            Items.Add(item);
            _barDirty = true;
            return item;
        }

        public void Close()
        {
            _chain.Clear();
            _hoverItem = null;
        }

        public override bool Contains(int mx, int my)
        {
            if (base.Contains(mx, my)) return true;
            for (int i = 0; i < _chain.Count; i++)
                if (RectHas(GetPopupRect(i), mx, my)) return true;
            return false;
        }

        public override void Click() { }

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

        private static void DrawCornerRingAA(Canvas canvas, Color color, float cx, float cy, float outerR, float innerR, int sx, int sy)
        {
            int minX = (int)Math.Floor(sx < 0 ? cx - outerR - 1f : cx - 1f);
            int maxX = (int)Math.Ceiling(sx < 0 ? cx + 1f : cx + outerR + 1f);
            int minY = (int)Math.Floor(sy < 0 ? cy - outerR - 1f : cy - 1f);
            int maxY = (int)Math.Ceiling(sy < 0 ? cy + 1f : cy + outerR + 1f);

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = sx < 0 ? (cx - (px + 0.5f)) : ((px + 0.5f) - cx);
                    float dy = sy < 0 ? (cy - (py + 0.5f)) : ((py + 0.5f) - cy);

                    if (dx <= -1f || dy <= -1f) continue;

                    float posDx = Math.Max(0f, dx);
                    float posDy = Math.Max(0f, dy);
                    float dist = (float)Math.Sqrt(posDx * posDx + posDy * posDy);

                    float outerCov = Clamp01(outerR - dist + 0.5f);
                    float innerCov = innerR > 0f ? Clamp01(dist - innerR + 0.5f) : 1f;
                    float cov = Math.Min(outerCov, innerCov);

                    Color pt = BlendAlpha(color, cov);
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

        private static void DrawRoundedOutlineAA(Canvas canvas, Color color, int x, int y, int width, int height, float radius, float thickness = 1f)
        {
            if (canvas == null || width <= 0 || height <= 0) return;

            radius = Math.Max(1f, Math.Min(radius, Math.Min(width, height) / 2f));
            float innerR = Math.Max(0f, radius - thickness);
            int rCeil = (int)Math.Ceiling(radius);
            int t = Math.Max(1, (int)Math.Round(thickness));

            if (width - rCeil * 2 > 0)
            {
                for (int i = 0; i < t; i++)
                {
                    canvas.DrawLine(color, x + rCeil, y + i, x + width - rCeil - 1, y + i);
                    canvas.DrawLine(color, x + rCeil, y + height - 1 - i, x + width - rCeil - 1, y + height - 1 - i);
                }
            }

            if (height - rCeil * 2 > 0)
            {
                for (int i = 0; i < t; i++)
                {
                    canvas.DrawLine(color, x + i, y + rCeil, x + i, y + height - rCeil - 1);
                    canvas.DrawLine(color, x + width - 1 - i, y + rCeil, x + width - 1 - i, y + height - rCeil - 1);
                }
            }

            DrawCornerRingAA(canvas, color, x + radius, y + radius, radius, innerR, -1, -1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + radius, radius, innerR, 1, -1);
            DrawCornerRingAA(canvas, color, x + radius, y + height - radius, radius, innerR, -1, 1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + height - radius, radius, innerR, 1, 1);
        }

        // ---------- Metin ----------

        private static int Measure(string text)
        {
            Font font = FontManager.UiFont;
            if (font is TrueTypeFont ttf) return ttf.MeasureString(text ?? "", FontManager.UiFontSize);
            return (text ?? "").Length * font.Width;
        }

        private static int FontH()
        {
            Font font = FontManager.UiFont;
            if (font is TrueTypeFont ttf) return ttf.GetLineHeight(FontManager.UiFontSize);
            return font.Height;
        }

        private static void DrawText(Canvas canvas, string text, Color color, int x, int y)
        {
            Font font = FontManager.UiFont;
            if (font is TrueTypeFont ttf) canvas.DrawString(text ?? "", ttf, FontManager.UiFontSize, color, x, y);
            else canvas.DrawString(text ?? "", font, color, x, y);
        }

        // ---------- Geometri ----------

        private static bool RectHas(Rectangle r, int mx, int my)
            => mx >= r.X && mx < r.X + r.Width && my >= r.Y && my < r.Y + r.Height;

        private static int ItemH(MenuItem it) => it.IsSeparator ? SeparatorHeight : ItemHeight;

        private Rectangle GetTopRect(int index)
        {
            int x = X + 4;
            for (int i = 0; i < index; i++) x += Measure(Items[i].Text) + TopPadding * 2;
            return new Rectangle(x, Y, Measure(Items[index].Text) + TopPadding * 2, Height);
        }

        private static int PopupWidth(MenuItem owner)
        {
            int maxText = 0, maxShortcut = 0;
            bool arrow = false;
            foreach (var c in owner.Children)
            {
                if (c.IsSeparator) continue;
                maxText = Math.Max(maxText, Measure(c.Text));
                if (c.Shortcut.Length > 0) maxShortcut = Math.Max(maxShortcut, Measure(c.Shortcut));
                if (c.HasChildren) arrow = true;
            }
            int w = PopupPadX * 2 + maxText;
            if (maxShortcut > 0) w += 24 + maxShortcut;
            if (arrow) w += 18;
            return Math.Max(MinPopupWidth, w);
        }

        private static int PopupHeight(MenuItem owner)
        {
            int h = PopupPadY * 2;
            foreach (var c in owner.Children) h += ItemH(c);
            return h;
        }

        private Rectangle GetPopupRect(int level)
        {
            MenuItem owner = _chain[level];
            int w = PopupWidth(owner);
            int h = PopupHeight(owner);

            if (level == 0)
            {
                int idx = Items.IndexOf(owner);
                Rectangle top = GetTopRect(Math.Max(0, idx));
                int px = top.X;
                if (px + w > _screenW) px = Math.Max(0, _screenW - w);
                return new Rectangle(px, top.Y + top.Height, w, h);
            }

            Rectangle pr = GetPopupRect(level - 1);
            MenuItem parent = _chain[level - 1];

            int y = pr.Y + PopupPadY;
            foreach (var c in parent.Children)
            {
                if (c == owner) break;
                y += ItemH(c);
            }

            int x = pr.X + pr.Width - 2;
            if (x + w > _screenW) x = pr.X - w + 2;
            return new Rectangle(x, y - PopupPadY, w, h);
        }

        private MenuItem? HitPopupItem(int level, int mx, int my)
        {
            Rectangle r = GetPopupRect(level);
            if (!RectHas(r, mx, my)) return null;

            int y = r.Y + PopupPadY;
            foreach (var c in _chain[level].Children)
            {
                int h = ItemH(c);
                if (my >= y && my < y + h) return c;
                y += h;
            }
            return null;
        }

        private int HitTop(int mx, int my)
        {
            for (int i = 0; i < Items.Count; i++)
                if (RectHas(GetTopRect(i), mx, my)) return i;
            return -1;
        }

        // ---------- Girdi ----------

        // Pencere her karede çağırsın. true = tıklama menü tarafından yutuldu.
        public bool Update()
        {
            if (!Visible) return false;

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool pressed = MouseManager.LeftButton;
            bool click = pressed && !_lastPressed;
            _lastPressed = pressed;

            int topIdx = HitTop(mx, my);
            _hoverTop = topIdx;

            int hitLevel = -1;
            MenuItem? hitItem = null;
            for (int lvl = _chain.Count - 1; lvl >= 0; lvl--)
            {
                var it = HitPopupItem(lvl, mx, my);
                if (it != null || RectHas(GetPopupRect(lvl), mx, my))
                {
                    hitLevel = lvl;
                    hitItem = it;
                    break;
                }
            }
            _hoverItem = hitItem;

            if (_chain.Count > 0 && !click)
            {
                if (topIdx >= 0)
                {
                    MenuItem t = Items[topIdx];
                    if (_chain[0] != t && t.HasChildren)
                    {
                        _chain.Clear();
                        _chain.Add(t);
                    }
                }
                else if (hitLevel >= 0 && hitItem != null && !hitItem.IsSeparator)
                {
                    while (_chain.Count > hitLevel + 1) _chain.RemoveAt(_chain.Count - 1);
                    if (hitItem.HasChildren && hitItem.Enabled) _chain.Add(hitItem);
                }
                return topIdx >= 0 || hitLevel >= 0;
            }

            if (!click) return false;

            if (topIdx >= 0)
            {
                MenuItem t = Items[topIdx];
                if (_chain.Count > 0 && _chain[0] == t) Close();
                else if (t.HasChildren) { _chain.Clear(); _chain.Add(t); }
                else { Close(); if (t.Enabled) t.OnClick?.Invoke(); }
                return true;
            }

            if (hitLevel >= 0)
            {
                if (hitItem == null || hitItem.IsSeparator || !hitItem.Enabled) return true;

                if (hitItem.HasChildren)
                {
                    while (_chain.Count > hitLevel + 1) _chain.RemoveAt(_chain.Count - 1);
                    _chain.Add(hitItem);
                    return true;
                }

                Close();
                hitItem.OnClick?.Invoke();
                return true;
            }

            if (_chain.Count > 0) Close();
            return false;
        }

        // ---------- Çizim: çubuk ----------

        private void EnsureBarCache()
        {
            int openIdx = _chain.Count > 0 ? Items.IndexOf(_chain[0]) : -1;

            if (_barDirty || _barCache == null || _barW != Width || _barH != Height ||
                _barOpenIdx != openIdx || _barHoverIdx != _hoverTop)
            {
                if (_barCache == null || _barCache.Width != Width || _barCache.Height != Height)
                    _barCache = new Canvas(Math.Max(1, Width), Math.Max(1, Height));

                _barCache.Clear(Color.Transparent);
                _barCache.DrawFilledRectangle(BarColor, 0, 0, Width, Height);
                _barCache.DrawLine(BarBorder, 0, Height - 1, Width - 1, Height - 1);

                for (int i = 0; i < Items.Count; i++)
                {
                    Rectangle r = GetTopRect(i);
                    int rx = r.X - X;

                    if (i == openIdx)
                        FillRoundedRectAA(_barCache, OpenColor, rx, 3, r.Width, Height - 7, ItemRadius);
                    else if (i == _hoverTop && Items[i].Enabled)
                        FillRoundedRectAA(_barCache, HoverColor, rx, 3, r.Width, Height - 7, ItemRadius);
                }

                _barW = Width; _barH = Height;
                _barOpenIdx = openIdx; _barHoverIdx = _hoverTop;
                _barDirty = false;
            }
        }

        // Sadece çubuğu çizer. Açılır menüler DrawPopups ile en son çizilmeli.
        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            _screenW = (int)canvas.Mode.Width;
            EnsureBarCache();

            if (_barCache != null)
                canvas.DrawCanvas(_barCache, X, Y);

            int fh = FontH();
            for (int i = 0; i < Items.Count; i++)
            {
                Rectangle r = GetTopRect(i);
                DrawText(canvas, Items[i].Text, Items[i].Enabled ? TextColor : DisabledColor,
                    r.X + TopPadding, r.Y + (Height - fh) / 2);
            }
        }

        // ---------- Çizim: açılır menüler ----------

        private PopupCache GetPopupCache(int level)
        {
            while (_popupCaches.Count <= level) _popupCaches.Add(new PopupCache());
            return _popupCaches[level];
        }

        private void EnsurePopupCache(int level, Rectangle r)
        {
            MenuItem owner = _chain[level];
            MenuItem? expanded = level + 1 < _chain.Count ? _chain[level + 1] : null;
            MenuItem? hl = (_hoverItem != null && owner.Children.Contains(_hoverItem)) ? _hoverItem : null;

            PopupCache pc = GetPopupCache(level);

            if (pc.Canvas != null && pc.Owner == owner && pc.Highlight == hl &&
                pc.Expanded == expanded && pc.W == r.Width && pc.H == r.Height)
                return;

            if (pc.Canvas == null || pc.Canvas.Width != r.Width || pc.Canvas.Height != r.Height)
                pc.Canvas = new Canvas(r.Width, r.Height);

            pc.Canvas.Clear(Color.Transparent);
            FillRoundedRectAA(pc.Canvas, PopupColor, 0, 0, r.Width, r.Height, PopupRadius);
            DrawRoundedOutlineAA(pc.Canvas, BarBorder, 0, 0, r.Width, r.Height, PopupRadius, 1f);

            int y = PopupPadY;
            foreach (var c in owner.Children)
            {
                int h = ItemH(c);

                if (c.IsSeparator)
                    pc.Canvas.DrawLine(BarBorder, 8, y + h / 2, r.Width - 9, y + h / 2);
                else if (c.Enabled && (c == hl || c == expanded))
                    FillRoundedRectAA(pc.Canvas, c == expanded ? OpenColor : HoverColor, 4, y, r.Width - 8, h, ItemRadius);

                y += h;
            }

            pc.Owner = owner; pc.Highlight = hl; pc.Expanded = expanded;
            pc.W = r.Width; pc.H = r.Height;
        }

        // Pencerenin TÜM kontrollerinden sonra çağır.
        public void DrawPopups(Canvas canvas)
        {
            if (!Visible || canvas == null) return;

            _screenW = (int)canvas.Mode.Width;
            int fh = FontH();

            for (int lvl = 0; lvl < _chain.Count; lvl++)
            {
                Rectangle r = GetPopupRect(lvl);
                EnsurePopupCache(lvl, r);

                Canvas? cache = _popupCaches[lvl].Canvas;
                if (cache != null)
                    canvas.DrawCanvas(cache, r.X, r.Y);

                int y = r.Y + PopupPadY;
                foreach (var c in _chain[lvl].Children)
                {
                    int h = ItemH(c);
                    if (!c.IsSeparator)
                    {
                        Color col = c.Enabled ? TextColor : DisabledColor;
                        int ty = y + (h - fh) / 2;

                        DrawText(canvas, c.Text, col, r.X + PopupPadX, ty);

                        if (c.HasChildren)
                            DrawText(canvas, ">", col, r.X + r.Width - PopupPadX - Measure(">"), ty);
                        else if (c.Shortcut.Length > 0)
                            DrawText(canvas, c.Shortcut, c.Enabled ? ShortcutColor : DisabledColor,
                                r.X + r.Width - PopupPadX - Measure(c.Shortcut), ty);
                    }
                    y += h;
                }
            }
        }
    }
}