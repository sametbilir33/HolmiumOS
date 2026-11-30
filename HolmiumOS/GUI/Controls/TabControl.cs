using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class TabPage
    {
        public string Title { get; set; }
        public bool ShowCloseButton { get; set; } = true;
        public List<Control> Controls { get; } = new List<Control>();

        public TabPage(string title, bool showCloseButton = true)
        {
            Title = title ?? "Sekme";
            ShowCloseButton = showCloseButton;
        }

        public void AddControl(Control control)
        {
            if (control != null)
                Controls.Add(control);
        }
    }

    public class TabControl : Control
    {
        public List<TabPage> Tabs { get; } = new List<TabPage>();
        public Action<int>? SelectedIndexChanged;

        // Kapatma ("x") butonuna basıldığında tetiklenir; kapanma/kapatmama kararını uygulama verir.
        public Action<int, TabPage>? OnTabCloseRequested;

        private int _selectedIndex = 0;
        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                int clamped = Tabs.Count == 0 ? 0 : Math.Clamp(value, 0, Tabs.Count - 1);
                if (_selectedIndex != clamped)
                {
                    _selectedIndex = clamped;
                    SyncTabVisibility();
                    SelectedIndexChanged?.Invoke(_selectedIndex);
                    Init.MarkSceneDirty();
                }
            }
        }

        public TabPage? SelectedTab =>
            Tabs.Count > 0 && _selectedIndex >= 0 && _selectedIndex < Tabs.Count ? Tabs[_selectedIndex] : null;

        public const int TabHeaderHeight = 32;
        private const int TabPadLeft = 12;
        private const int TabPadRightWithClose = 28;
        private const int TabPadRightNoClose = 12;
        private const int TabGap = 5;
        private const int CloseBtnSize = 16;
        private const int CloseBtnRightMargin = 6;
        private const float TabRadius = 7f;
        private const float CloseBtnRadius = 4f;
        private const float BodyRadius = 8f;

        private static readonly Color BarBackground = Color.FromArgb(35, 35, 39);
        private static readonly Color BodyBackground = Color.FromArgb(42, 42, 47);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color ActiveAccent = Color.FromArgb(96, 205, 255);
        private static readonly Color ActiveTabFill = Color.FromArgb(53, 53, 57);
        private static readonly Color HoverTabFill = Color.FromArgb(62, 62, 68);
        private static readonly Color CloseHoverFill = Color.FromArgb(196, 43, 28);
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color MutedTextColor = Color.FromArgb(170, 170, 178);

        private int _hoveredTabIndex = -1;
        private int _hoveredCloseTabIndex = -1;
        private bool _lastLeftDown;

        public TabControl(int x, int y, int width, int height) : base(x, y, width, height)
        {
        }

        public TabPage AddTab(string title, bool showCloseButton = true)
        {
            var page = new TabPage(title, showCloseButton);
            Tabs.Add(page);
            SyncTabVisibility();
            return page;
        }

        public void RemoveTabAt(int index)
        {
            if (index < 0 || index >= Tabs.Count) return;

            Tabs.RemoveAt(index);

            if (Tabs.Count == 0)
            {
                _selectedIndex = 0;
            }
            else if (_selectedIndex >= Tabs.Count)
            {
                _selectedIndex = Tabs.Count - 1;
            }
            else if (index < _selectedIndex)
            {
                _selectedIndex--;
            }

            SyncTabVisibility();
            SelectedIndexChanged?.Invoke(_selectedIndex);
            Init.MarkSceneDirty();
        }

        public void SyncTabVisibility()
        {
            for (int t = 0; t < Tabs.Count; t++)
            {
                bool active = t == _selectedIndex;
                foreach (var c in Tabs[t].Controls)
                {
                    if (c != null)
                        c.Visible = active;
                }
            }
        }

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

        private int GetTabWidth(TabPage page)
        {
            int rightPad = page.ShowCloseButton ? TabPadRightWithClose : TabPadRightNoClose;
            return Math.Max(78, Measure(page.Title) + TabPadLeft + rightPad);
        }

        private Rectangle GetTabHeaderRect(int index)
        {
            int cx = X + 4;
            for (int i = 0; i < index && i < Tabs.Count; i++)
                cx += GetTabWidth(Tabs[i]) + TabGap;

            int w = (index >= 0 && index < Tabs.Count) ? GetTabWidth(Tabs[index]) : 78;
            return new Rectangle(cx, Y + 2, w, TabHeaderHeight - 2);
        }

        private Rectangle GetCloseButtonRect(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= Tabs.Count || !Tabs[tabIndex].ShowCloseButton)
                return Rectangle.Empty;

            Rectangle tabRect = GetTabHeaderRect(tabIndex);
            int bx = tabRect.X + tabRect.Width - CloseBtnSize - CloseBtnRightMargin;
            int by = tabRect.Y + (tabRect.Height - CloseBtnSize) / 2;
            return new Rectangle(bx, by, CloseBtnSize, CloseBtnSize);
        }

        private int HitTestCloseButton(int mx, int my)
        {
            for (int i = 0; i < Tabs.Count; i++)
            {
                Rectangle closeRect = GetCloseButtonRect(i);
                if (!closeRect.IsEmpty && mx >= closeRect.X && mx < closeRect.X + closeRect.Width &&
                    my >= closeRect.Y && my < closeRect.Y + closeRect.Height)
                    return i;
            }
            return -1;
        }

        private int HitTestTab(int mx, int my)
        {
            for (int i = 0; i < Tabs.Count; i++)
            {
                Rectangle r = GetTabHeaderRect(i);
                if (mx >= r.X && mx < r.X + r.Width && my >= r.Y && my < r.Y + r.Height)
                    return i;
            }
            return -1;
        }

        private void TriggerCloseOrSelect(int mx, int my)
        {
            int closeHit = HitTestCloseButton(mx, my);
            if (closeHit >= 0)
            {
                OnTabCloseRequested?.Invoke(closeHit, Tabs[closeHit]);
                Init.MarkSceneDirty();
                return;
            }

            int tabHit = HitTestTab(mx, my);
            if (tabHit >= 0)
            {
                SelectedIndex = tabHit;
            }
        }

        public void Update()
        {
            if (!Visible) return;

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool leftDown = MouseManager.LeftButton;
            bool clicked = leftDown && !_lastLeftDown;
            _lastLeftDown = leftDown;

            int closeHover = HitTestCloseButton(mx, my);
            int tabHover = HitTestTab(mx, my);

            if (tabHover != _hoveredTabIndex || closeHover != _hoveredCloseTabIndex)
            {
                _hoveredTabIndex = tabHover;
                _hoveredCloseTabIndex = closeHover;
                Init.MarkSceneDirty();
            }

            if (clicked)
            {
                // Click() handles tab selection and close
            }
        }

        public override void Click()
        {
            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            TriggerCloseOrSelect(mx, my);
        }

        // ---------- AA Rounded Yardımcıları ----------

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

            int midX = x + rCeil;
            int midW = width - rCeil * 2;
            if (midW > 0)
                canvas.DrawFilledRectangle(color, midX, y, midW, height);

            int midY = y + rCeil;
            int midH = height - rCeil * 2;
            if (midH > 0)
            {
                canvas.DrawFilledRectangle(color, x, midY, rCeil, midH);
                canvas.DrawFilledRectangle(color, x + width - rCeil, midY, rCeil, midH);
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

            if (width - rCeil * 2 > 0)
            {
                canvas.DrawLine(color, x + rCeil, y, x + width - rCeil - 1, y);
                canvas.DrawLine(color, x + rCeil, y + height - 1, x + width - rCeil - 1, y + height - 1);
            }

            if (height - rCeil * 2 > 0)
            {
                canvas.DrawLine(color, x, y + rCeil, x, y + height - rCeil - 1);
                canvas.DrawLine(color, x + width - 1, y + rCeil, x + width - 1, y + height - rCeil - 1);
            }

            DrawCornerRingAA(canvas, color, x + radius, y + radius, radius, innerR, -1, -1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + radius, radius, innerR, 1, -1);
            DrawCornerRingAA(canvas, color, x + radius, y + height - radius, radius, innerR, -1, 1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + height - radius, radius, innerR, 1, 1);
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            int bodyY = Y + TabHeaderHeight;
            int bodyH = Math.Max(1, Height - TabHeaderHeight);

            if (SelectedTab != null)
            {
                for (int c = 0; c < SelectedTab.Controls.Count; c++)
                {
                    if (SelectedTab.Controls[c] is RichTextBox rtb)
                    {
                        rtb.X = 8;
                        rtb.Y = 8;
                        rtb.Width = Math.Max(100, Width - 16);
                        rtb.Height = Math.Max(80, bodyH - 16);
                    }
                }
            }

            canvas.DrawFilledRectangle(BarBackground, X, Y, Width, TabHeaderHeight);
            FillRoundedRectAA(canvas, BodyBackground, X, bodyY, Width, bodyH, BodyRadius);
            DrawRoundedOutlineAA(canvas, BorderColor, X, bodyY, Width, bodyH, BodyRadius, 1f);

            int fh = FontH();

            for (int i = 0; i < Tabs.Count; i++)
            {
                TabPage page = Tabs[i];
                Rectangle r = GetTabHeaderRect(i);
                bool selected = i == _selectedIndex;
                bool hovered = i == _hoveredTabIndex;

                Color fill = selected ? ActiveTabFill : (hovered ? HoverTabFill : BarBackground);
                Color outline = selected ? ActiveAccent : BorderColor;

                if (selected || hovered)
                {
                    FillRoundedRectAA(canvas, fill, r.X, r.Y, r.Width, r.Height, TabRadius);
                    DrawRoundedOutlineAA(canvas, outline, r.X, r.Y, r.Width, r.Height, TabRadius, 1f);
                }

                if (selected)
                {
                    canvas.DrawFilledRectangle(ActiveAccent, r.X + 8, r.Y + r.Height - 3, Math.Max(1, r.Width - 16), 2);
                }

                string title = page.Title;
                int tx = r.X + TabPadLeft;
                int ty = r.Y + (r.Height - fh) / 2;
                DrawText(canvas, title, selected ? TextColor : MutedTextColor, tx, ty);

                if (page.ShowCloseButton)
                {
                    Rectangle closeRect = GetCloseButtonRect(i);
                    bool closeHovered = i == _hoveredCloseTabIndex;

                    if (closeHovered)
                    {
                        FillRoundedRectAA(canvas, CloseHoverFill, closeRect.X, closeRect.Y, closeRect.Width, closeRect.Height, CloseBtnRadius);
                    }

                    Color xCol = closeHovered ? Color.White : (selected ? TextColor : MutedTextColor);
                    int x1 = closeRect.X + 4;
                    int y1 = closeRect.Y + 4;
                    int x2 = closeRect.X + closeRect.Width - 5;
                    int y2 = closeRect.Y + closeRect.Height - 5;
                    canvas.DrawLine(xCol, x1, y1, x2, y2);
                    canvas.DrawLine(xCol, x2, y1, x1, y2);
                }
            }

            TabPage? activePage = SelectedTab;
            if (activePage != null)
            {
                for (int i = 0; i < activePage.Controls.Count; i++)
                {
                    var ctrl = activePage.Controls[i];
                    if (ctrl == null || !ctrl.Visible) continue;

                    int ox = ctrl.X;
                    int oy = ctrl.Y;
                    ctrl.X = X + ox;
                    ctrl.Y = bodyY + oy;

                    ctrl.Draw(canvas);

                    ctrl.X = ox;
                    ctrl.Y = oy;
                }
            }
        }
    }
}