using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI;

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
        private const int SelectionAnimationDurationMs = AnimationTiming.TransitionDurationMs;
        private long _selectionAnimationStartedAt = -1;
        private int _selectionFromX;
        private int _selectionFromWidth;
        private Canvas? _pageContentCache;
        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                int clamped = Tabs.Count == 0 ? 0 : Math.Clamp(value, 0, Tabs.Count - 1);
                if (_selectedIndex != clamped)
                {
                    Rectangle previousRect = Tabs.Count > 0
                        ? GetTabHeaderRect(_selectedIndex)
                        : Rectangle.Empty;
                    _selectedIndex = clamped;
                    BeginSelectionAnimation(previousRect);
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

            int previousIndex = _selectedIndex;
            Rectangle previousRect = Tabs.Count > 0
                ? GetTabHeaderRect(_selectedIndex)
                : Rectangle.Empty;
            Tabs.RemoveAt(index);

            if (Tabs.Count == 0)
                _selectedIndex = 0;
            else if (_selectedIndex >= Tabs.Count)
                _selectedIndex = Tabs.Count - 1;
            else if (index < _selectedIndex)
                _selectedIndex--;

            if (Tabs.Count > 0 && index <= previousIndex)
                BeginSelectionAnimation(previousRect);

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

        private void BeginSelectionAnimation(Rectangle previousRect)
        {
            if (previousRect.IsEmpty)
                return;

            _selectionFromX = previousRect.X - X;
            _selectionFromWidth = previousRect.Width;
            _selectionAnimationStartedAt = AnimationTiming.NowMs;
        }

        private float GetSelectionProgress()
        {
            if (_selectionAnimationStartedAt < 0)
                return 1f;

            return Math.Clamp(
                (AnimationTiming.NowMs - _selectionAnimationStartedAt) / (float)SelectionAnimationDurationMs,
                0f,
                1f);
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
            LayoutPageControls();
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
                if (pc is Splitter)
                {
                    pc.X -= X;
                    pc.Y -= bodyAbsY;
                }
                else
                {
                    pc.X = ox;
                    pc.Y = oy;
                }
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
            LayoutPageControls();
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
                pc.ClickAt(mx, my);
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

                if (pc is Panel panel &&
                    TryClickContainerChildren(panel.Children, pAbsX, pAbsY, mx, my))
                {
                    pc.Focused = false;
                    pc.X = ox;
                    pc.Y = oy;
                    return true;
                }

                if (pc is GroupBox groupBox &&
                    TryClickContainerChildren(groupBox.Children, pAbsX, pAbsY, mx, my))
                {
                    pc.Focused = false;
                    pc.X = ox;
                    pc.Y = oy;
                    return true;
                }

                if (pc is ListBox pageListBox)
                    pageListBox.HandleAbsoluteClick(mx, my, pAbsX, pAbsY);
                else if (pc is ListView pageListView)
                    pageListView.HandleAbsoluteClick(mx, my, pAbsX, pAbsY);
                else if (pc is RichTextBox pageRtb)
                    pageRtb.ClickAt(mx, my);
                else
                    pc.ClickAt(mx, my);

                pc.X = ox;
                pc.Y = oy;
                return true;
            }

            return false;
        }

        private static bool TryClickContainerChildren(
            IReadOnlyList<Control> children,
            int containerAbsX,
            int containerAbsY,
            int mx,
            int my)
        {
            for (int i = children.Count - 1; i >= 0; i--)
            {
                Control child = children[i];
                if (child == null || !child.Visible)
                    continue;

                int childAbsX = containerAbsX + child.X;
                int childAbsY = containerAbsY + child.Y;
                bool contains = mx >= childAbsX && mx <= childAbsX + child.Width &&
                                my >= childAbsY && my <= childAbsY + child.Height;
                if (!contains)
                    continue;

                if (child is Panel panel &&
                    TryClickContainerChildren(panel.Children, childAbsX, childAbsY, mx, my))
                    return true;

                if (child is GroupBox groupBox &&
                    TryClickContainerChildren(groupBox.Children, childAbsX, childAbsY, mx, my))
                    return true;

                child.Focused = true;
                int oldX = child.X;
                int oldY = child.Y;
                child.X = childAbsX;
                child.Y = childAbsY;

                if (child is ListBox listBox)
                    listBox.HandleAbsoluteClick(mx, my, childAbsX, childAbsY);
                else if (child is ListView listView)
                    listView.HandleAbsoluteClick(mx, my, childAbsX, childAbsY);
                else if (child is CalendarControl calendar)
                {
                    calendar.RebuildCells();
                    calendar.ClickAt(mx, my);
                }
                else
                    child.ClickAt(mx, my);

                child.X = oldX;
                child.Y = oldY;
                return true;
            }

            return false;
        }

        // ---------- Çizim ----------

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            LayoutPageControls();
            int bodyY = Y + TabHeaderHeight;
            int bodyH = Math.Max(1, Height - TabHeaderHeight);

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

            if (SelectedTab != null)
            {
                Rectangle selectedRect = GetTabHeaderRect(_selectedIndex);
                float eased = AnimationTiming.Ease(GetSelectionProgress());
                int targetX = selectedRect.X - X;
                int markerX = X + (int)Math.Round(
                    _selectionFromX + (targetX - _selectionFromX) * eased) + 8;
                int markerWidth = (int)Math.Round(
                    _selectionFromWidth + (selectedRect.Width - _selectionFromWidth) * eased) - 16;
                canvas.DrawFilledRectangle(
                    ActiveAccent,
                    markerX,
                    selectedRect.Y + selectedRect.Height - 3,
                    Math.Max(1, markerWidth),
                    2);
            }

            // Sayfa içi kontroller: normal → en son picker'lar
            TabPage? activePage = SelectedTab;
            if (activePage != null)
            {
                float progress = GetSelectionProgress();
                if (progress < 1f)
                {
                    if (_pageContentCache == null ||
                        _pageContentCache.Width != Width ||
                        _pageContentCache.Height != bodyH)
                        _pageContentCache = new Canvas(Width, bodyH);

                    _pageContentCache.Clear(Color.Transparent);
                    DrawPageControls(_pageContentCache, activePage, 0, 0);

                    byte opacity = (byte)Math.Clamp((int)(255f * AnimationTiming.Ease(progress)), 0, 255);
                    canvas.DrawCanvas(_pageContentCache, X, bodyY, opacity);
                    Init.MarkSceneDirty();
                }
                else
                    DrawPageControls(canvas, activePage, X, bodyY);
            }
        }

        private void LayoutPageControls()
        {
            float scaleX = BaseWidth > 0 ? (float)Width / BaseWidth : 1f;
            int baseBodyHeight = Math.Max(1, BaseHeight - TabHeaderHeight);
            int currentBodyHeight = Math.Max(1, Height - TabHeaderHeight);
            float scaleY = (float)currentBodyHeight / baseBodyHeight;

            foreach (TabPage page in Tabs)
                ScaleControls(page.Controls, scaleX, scaleY);

            TabPage? selectedPage = SelectedTab;
            if (selectedPage == null)
                return;

            int bodyHeight = Math.Max(1, Height - TabHeaderHeight);
            foreach (Control control in selectedPage.Controls)
            {
                if (control is RichTextBox richTextBox)
                {
                    richTextBox.X = 8;
                    richTextBox.Y = 8;
                    richTextBox.Width = Math.Max(100, Width - 16);
                    richTextBox.Height = Math.Max(80, bodyHeight - 16);
                }
            }
        }

        private static void ScaleControls(IReadOnlyList<Control> controls, float scaleX, float scaleY)
        {
            for (int i = 0; i < controls.Count; i++)
            {
                Control control = controls[i];
                control.X = (int)Math.Round(control.BaseX * scaleX);
                control.Y = (int)Math.Round(control.BaseY * scaleY);
                control.Width = Math.Max(1, (int)Math.Round(control.BaseWidth * scaleX));
                control.Height = Math.Max(1, (int)Math.Round(control.BaseHeight * scaleY));

                if (control is Panel panel)
                    ScaleControls(panel.Children, GetScale(panel.Width, panel.BaseWidth, scaleX),
                        GetScale(panel.Height, panel.BaseHeight, scaleY));
                else if (control is GroupBox groupBox)
                    ScaleControls(groupBox.Children, GetScale(groupBox.Width, groupBox.BaseWidth, scaleX),
                        GetScale(groupBox.Height, groupBox.BaseHeight, scaleY));
                else if (control is TabControl tabControl)
                    tabControl.LayoutPageControls();
            }
        }

        private static float GetScale(int size, int baseSize, float fallback)
        {
            return baseSize > 0 ? (float)size / baseSize : fallback;
        }

        private static void DrawPageControls(Canvas canvas, TabPage page, int originX, int originY)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool drawPickers = pass == 1;
                for (int i = 0; i < page.Controls.Count; i++)
                {
                    Control? control = page.Controls[i];
                    if (control == null || !control.Visible)
                        continue;

                    bool isPicker = control is DatePicker || control is ColorPicker;
                    if (isPicker != drawPickers)
                        continue;

                    int oldX = control.X;
                    int oldY = control.Y;
                    control.X = originX + oldX;
                    control.Y = originY + oldY;
                    control.Draw(canvas);
                    control.X = oldX;
                    control.Y = oldY;
                }
            }
        }
    }
}