using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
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
                _selectedIndex = 0;
            else if (_selectedIndex >= Tabs.Count)
                _selectedIndex = Tabs.Count - 1;
            else if (index < _selectedIndex)
                _selectedIndex--;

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

        private int GetTabWidth(TabPage page)
        {
            int rightPad = page.ShowCloseButton ? TabPadRightWithClose : TabPadRightNoClose;
            return Math.Max(78, ControlVisuals.TextWidth(page.Title) + TabPadLeft + rightPad);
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
                SelectedIndex = tabHit;
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            base.UpdateInput(mouseX, mouseY, leftDown);

            TabPage? page = SelectedTab;
            if (page == null) return;

            int bodyAbsY = Y + TabHeaderHeight;
            for (int i = 0; i < page.Controls.Count; i++)
            {
                var pc = page.Controls[i];
                if (pc == null || !pc.Visible) continue;

                int ox = pc.X, oy = pc.Y;
                pc.X = X + ox;
                pc.Y = bodyAbsY + oy;
                pc.UpdateInput(mouseX, mouseY, leftDown);
                pc.X = ox;
                pc.Y = oy;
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

        // ---------- Sayfa içi tıklama (picker'lar öncelikli) ----------

        /// <summary>
        /// Sayfa içindeki bir kontrole mutlak koordinatla tıklama.
        /// DatePicker/ColorPicker her zaman önce işlenir; onların popup'ları da kapsanır.
        /// Dönüş: tıklama bir kontrole gittiyse true.
        /// </summary>
        public bool ClickPageControlAt(int absX, int absY, int mx, int my)
        {
            TabPage? page = SelectedTab;
            if (page == null) return false;

            int bodyAbsY = absY + TabHeaderHeight;

            // 1) DatePicker / ColorPicker — en üst katman
            for (int j = page.Controls.Count - 1; j >= 0; j--)
            {
                var pc = page.Controls[j];
                if (pc == null || !pc.Visible) continue;
                if (pc is not DatePicker && pc is not ColorPicker) continue;

                int pAbsX = absX + pc.X;
                int pAbsY = bodyAbsY + pc.Y;

                bool contains = mx >= pAbsX && mx <= pAbsX + pc.Width &&
                                my >= pAbsY && my <= pAbsY + pc.Height;

                if (pc is ColorPicker cp && cp.IsOpen)
                    contains = mx >= pAbsX && mx <= pAbsX + cp.PopupWidth &&
                               my >= pAbsY && my <= pAbsY + pc.Height + 156;
                else if (pc is DatePicker dp && dp.IsOpen)
                    contains = mx >= pAbsX && mx <= pAbsX + dp.PopupWidth &&
                               my >= pAbsY && my <= pAbsY + pc.Height + DatePicker.PopupHeight + 4;

                if (!contains) continue;

                pc.Focused = true;

                int ox = pc.X, oy = pc.Y;
                pc.X = pAbsX;
                pc.Y = pAbsY;
                pc.Click();
                pc.X = ox;
                pc.Y = oy;
                return true;
            }

            // 2) Normal kontroller
            for (int j = page.Controls.Count - 1; j >= 0; j--)
            {
                var pc = page.Controls[j];
                if (pc == null || !pc.Visible) continue;
                if (pc is DatePicker || pc is ColorPicker) continue;

                int pAbsX = absX + pc.X;
                int pAbsY = bodyAbsY + pc.Y;

                if (mx < pAbsX || mx > pAbsX + pc.Width || my < pAbsY || my > pAbsY + pc.Height)
                    continue;

                pc.Focused = true;

                int ox = pc.X, oy = pc.Y;
                pc.X = pAbsX;
                pc.Y = pAbsY;

                if (pc is ListBox pageListBox)
                    pageListBox.HandleAbsoluteClick(mx, my, pAbsX, pAbsY);
                else if (pc is RichTextBox pageRtb)
                    pageRtb.Click();
                else
                    pc.Click();

                pc.X = ox;
                pc.Y = oy;
                return true;
            }

            return false;
        }

        // ---------- Çizim ----------

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            int bodyY = Y + TabHeaderHeight;
            int bodyH = Math.Max(1, Height - TabHeaderHeight);

            // RichTextBox otomatik boyutlandırma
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

            // Başlık çubuğu + gövde (cache'li)
            canvas.DrawFilledRectangle(BarBackground, X, Y, Width, TabHeaderHeight);
            ControlVisuals.BoxCached(canvas, X, bodyY, Width, bodyH, BodyBackground, BorderColor, BodyRadius);

            int fh = ControlVisuals.TextHeight();

            for (int i = 0; i < Tabs.Count; i++)
            {
                TabPage page = Tabs[i];
                Rectangle r = GetTabHeaderRect(i);
                bool selected = i == _selectedIndex;
                bool hovered = i == _hoveredTabIndex;

                Color fill = selected ? ActiveTabFill : (hovered ? HoverTabFill : BarBackground);
                Color outline = selected ? ActiveAccent : BorderColor;

                if (selected || hovered)
                    ControlVisuals.BoxCached(canvas, r.X, r.Y, r.Width, r.Height, fill, outline, TabRadius);

                if (selected)
                    canvas.DrawFilledRectangle(ActiveAccent, r.X + 8, r.Y + r.Height - 3, Math.Max(1, r.Width - 16), 2);

                string title = page.Title;
                int tx = r.X + TabPadLeft;
                int ty = r.Y + (r.Height - fh) / 2;
                ControlVisuals.TextAt(canvas, title, selected ? TextColor : MutedTextColor, tx, ty);

                if (page.ShowCloseButton)
                {
                    Rectangle closeRect = GetCloseButtonRect(i);
                    bool closeHovered = i == _hoveredCloseTabIndex;

                    if (closeHovered)
                        ControlVisuals.BoxCached(canvas, closeRect.X, closeRect.Y, closeRect.Width, closeRect.Height, CloseHoverFill, CloseHoverFill, CloseBtnRadius);

                    Color xCol = closeHovered ? Color.White : (selected ? TextColor : MutedTextColor);
                    int x1 = closeRect.X + 4;
                    int y1 = closeRect.Y + 4;
                    int x2 = closeRect.X + closeRect.Width - 5;
                    int y2 = closeRect.Y + closeRect.Height - 5;
                    canvas.DrawLine(xCol, x1, y1, x2, y2);
                    canvas.DrawLine(xCol, x2, y1, x1, y2);
                }
            }

            // Sayfa içi kontroller: normal → en son picker'lar
            TabPage? activePage = SelectedTab;
            if (activePage != null)
            {
                // 1) Normal kontroller (DatePicker / ColorPicker hariç)
                for (int i = 0; i < activePage.Controls.Count; i++)
                {
                    var ctrl = activePage.Controls[i];
                    if (ctrl == null || !ctrl.Visible) continue;
                    if (ctrl is DatePicker || ctrl is ColorPicker) continue;

                    int ox = ctrl.X;
                    int oy = ctrl.Y;
                    ctrl.X = X + ox;
                    ctrl.Y = bodyY + oy;

                    ctrl.Draw(canvas);

                    ctrl.X = ox;
                    ctrl.Y = oy;
                }

                // 2) DatePicker / ColorPicker EN ÜSTTE
                for (int i = 0; i < activePage.Controls.Count; i++)
                {
                    var ctrl = activePage.Controls[i];
                    if (ctrl == null || !ctrl.Visible) continue;
                    if (ctrl is not DatePicker && ctrl is not ColorPicker) continue;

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