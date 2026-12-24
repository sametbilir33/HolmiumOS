using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;
using System.Drawing;

namespace HolmiumOS.GUI
{
    public static class WindowManager
    {
        private static List<Window> windows = new List<Window>();
        public static Window? activeWindow;
        private static bool wasLeftPressed = false;
        private static bool wasRightPressed = false;

        private static Control? hoveredControl;

        public static void Add(Window window)
        {
            window.BeginOpen();
            windows.Add(window);
            Focus(window);
            Init.MarkSceneDirty();
        }

        public static void Remove(Window window)
        {
            window.Menu?.Close();
            window.ContextMenu?.Close();

            if (activeWindow == window)
                activeWindow = null;

            if (Taskbar.SelectedWindow == window)
                Taskbar.SelectedWindow = null;

            windows.Remove(window);
            AppManager.Close(window.App);

            for (int i = windows.Count - 1; i >= 0; i--)
            {
                if (!windows[i].IsMinimized)
                {
                    Focus(windows[i]);
                    break;
                }
            }

            Init.MarkSceneDirty();
        }

        public static void CloseAll()
        {
            while (windows.Count > 0)
                Remove(windows[windows.Count - 1]);

            activeWindow = null;
            Taskbar.SelectedWindow = null;
            Init.MarkSceneDirty();
        }

        public static void Minimize(Window window)
        {
            if (window == null)
                return;

            window.IsMinimized = true;
            window.Active = false;

            if (Taskbar.SelectedWindow == window)
                Taskbar.SelectedWindow = null;

            if (activeWindow == window)
            {
                activeWindow = null;

                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    if (!windows[i].IsMinimized)
                    {
                        Focus(windows[i]);
                        break;
                    }
                }
            }

            Init.MarkSceneDirty();
        }

        public static void Restore(Window window)
        {
            if (window == null)
                return;

            window.IsMinimized = false;
            Focus(window);
            Init.MarkSceneDirty();
        }

        public static void Tick()
        {
            for (int i = windows.Count - 1; i >= 0; i--)
            {
                if (windows[i] != null && windows[i].CloseFinished)
                    Remove(windows[i]);
            }
        }

        public static void Draw(Canvas canvas)
        {
            if (windows == null || windows.Count == 0)
                return;

            int count = windows.Count;

            for (int i = 0; i < count; i++)
            {
                if (i >= windows.Count)
                    break;

                if (windows[i] != null)
                {
                    windows[i].Draw(canvas);
                }
            }

        }

        private static Rectangle GetWindowBounds(Window w)
        {
            return new Rectangle(w.X, w.Y, w.Width, w.Height);
        }

        public static void DrawContextMenuOverlay(Canvas canvas)
        {
            if (activeWindow != null && !activeWindow.IsMinimized)
                activeWindow.DrawContextMenuOverlay(canvas);
        }

        public static bool ContainsOpenContextMenu(int mouseX, int mouseY)
        {
            for (int i = windows.Count - 1; i >= 0; i--)
            {
                Window window = windows[i];
                if (window != null && !window.IsMinimized && window.ContainsOpenContextMenu(mouseX, mouseY))
                    return true;
            }

            return false;
        }

        public static void Focus(Window window)
        {
            if (window == null || activeWindow == window)
                return;

            if (activeWindow != null)
                activeWindow.Active = false;

            activeWindow = window;
            activeWindow.Active = true;
            Taskbar.SelectedWindow = window;

            if (windows.Contains(window))
            {
                windows.Remove(window);
                windows.Add(window);
            }

            Init.MarkSceneDirty();
        }

        public static void ClearFocus()
        {
            if (activeWindow != null)
            {
                activeWindow.Active = false;
                activeWindow = null;
                Taskbar.SelectedWindow = null;
                Init.MarkSceneDirty();
            }
        }

        public static List<Window> GetWindows()
        {
            return windows;
        }

        public static bool HasPointerCapture
        {
            get
            {
                for (int i = 0; i < windows.Count; i++)
                {
                    Window window = windows[i];
                    if (window != null && (window.Dragging || window.Resizing))
                        return true;
                }
                return false;
            }
        }

        public static Window? GetWindowAtPointer(int mouseX, int mouseY)
        {
            for (int i = windows.Count - 1; i >= 0; i--)
            {
                Window window = windows[i];
                if (window != null && !window.IsMinimized &&
                    (window.Contains(mouseX, mouseY) || window.ResizeContains(mouseX, mouseY)))
                    return window;
            }
            return null;
        }

        public static void UpdateMouse(Canvas canvas)
        {
            Tick();
            if (UserManager.IsLocked)
                return;

            UpdateControlCursor();
            UpdateToolTip(canvas);

            int mx = MouseManager.X;
            int my = MouseManager.Y;
            bool isLeftPressed = MouseManager.LeftButton;
            bool isRightPressed = MouseManager.RightButton;

            Window? hoverTarget = GetWindowAtPointer(mx, my);

            for (int i = 0; i < windows.Count; i++)
            {
                Window w = windows[i];
                if (w == null) continue;

                if (w == hoverTarget)
                    w.UpdateCaptionHover(mx, my, isLeftPressed);
                else
                    w.UpdateCaptionHover(-1000, -1000, false);
            }

            Window? systemMenuOwner = activeWindow?.SystemMenuOpen == true ? activeWindow : null;
            bool menuConsumed = activeWindow != null && activeWindow.UpdateInput();

            if (isRightPressed && !wasRightPressed)
            {
                bool handled = false;
                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    if (i >= windows.Count)
                        break;

                    Window window = windows[i];
                    if (window == null || window.IsMinimized || window.IsClosing)
                        continue;

                    if (window.Contains(mx, my))
                    {
                        Focus(window);
                        if (window.HandleRightClick(mx, my, canvas.Width, canvas.Height))
                            Init.MarkSceneDirty();
                        handled = true;
                        break;
                    }
                }

                if (!handled)
                    activeWindow?.ContextMenu?.Close();

                wasLeftPressed = isLeftPressed;
                wasRightPressed = isRightPressed;
                return;
            }

            if (isLeftPressed && !wasLeftPressed && !menuConsumed)
            {
                if (NotificationManager.Contains(mx, my, canvas))
                {
                    wasLeftPressed = isLeftPressed;
                    wasRightPressed = isRightPressed;
                    return;
                }

                if (Taskbar.ContainsClock(mx, my, canvas))
                {
                    AppManager.Run<Apps.CalendarApp>();
                    Init.MarkSceneDirty();
                    wasLeftPressed = isLeftPressed;
                    wasRightPressed = isRightPressed;
                    return;
                }

                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    if (i >= windows.Count)
                        break;

                    Window window = windows[i];

                    if (window == null || window.IsMinimized)
                        continue;

                    if (window.IconContains(mx, my))
                    {
                        Focus(window);
                        window.HandleIconClick(canvas.Width, canvas.Height, window == systemMenuOwner);
                        Init.MarkSceneDirty();
                        wasLeftPressed = isLeftPressed;
                        wasRightPressed = isRightPressed;
                        return;
                    }

                    if (window.CloseContains(mx, my))
                    {
                        window.BeginClose();
                        wasLeftPressed = isLeftPressed;
                        wasRightPressed = isRightPressed;
                        return;
                    }

                    if (window.MaximizeContains(mx, my))
                    {
                        window.ToggleMaximize(canvas);
                        Focus(window);
                        Init.MarkSceneDirty();
                        wasLeftPressed = isLeftPressed;
                        wasRightPressed = isRightPressed;
                        return;
                    }

                    if (window.MinimizeContains(mx, my))
                    {
                        Minimize(window);
                        wasLeftPressed = isLeftPressed;
                        wasRightPressed = isRightPressed;
                        return;
                    }

                    bool pickerOpen = window.HasOpenPickerPopup;
                    if (!pickerOpen && window.ResizeContains(mx, my))
                    {
                        Focus(window);
                        window.StartResize(mx, my);
                        Init.MarkSceneDirty();
                        wasLeftPressed = isLeftPressed;
                        wasRightPressed = isRightPressed;
                        return;
                    }

                    bool inOpenPicker = pickerOpen && window.ContainsOpenPickerPopup(mx, my);
                    if (inOpenPicker || window.Contains(mx, my))
                    {
                        Focus(window);

                        if (!inOpenPicker && window.TitleContains(mx, my))
                        {
                            window.StartDrag(mx, my);
                        }
                        else
                        {
                            window.CheckControlsClick(mx, my);
                        }

                        Init.MarkSceneDirty();
                        wasLeftPressed = isLeftPressed;
                        wasRightPressed = isRightPressed;
                        return;
                    }
                }

                bool onTaskbar = my >= canvas.Height - Taskbar.Height;
                bool onStartMenu = Taskbar.MenuOpen && TaskbarMenu.IsInside(mx, my);
                if (!onTaskbar && !onStartMenu)
                    ClearFocus();
            }

            // 3. Sol tuş basılı tutulurken (Resize / Drag)
            if (isLeftPressed)
            {
                int count = windows.Count;

                for (int i = 0; i < count; i++)
                {
                    if (i >= windows.Count)
                        break;

                    Window window = windows[i];
                    if (window == null)
                        continue;

                    if (window.Resizing)
                    {
                        Rectangle before = GetWindowBounds(window);
                        window.Resize(mx, my, canvas);
                        Rectangle after = GetWindowBounds(window);
                        Init.MarkMovedRect(before, after);
                    }
                    else if (window.Dragging)
                    {
                        Rectangle before = GetWindowBounds(window);
                        window.Drag(mx, my, canvas);
                        Rectangle after = GetWindowBounds(window);
                        Init.MarkMovedRect(before, after);
                    }
                }
            }
            else
            {
                int count = windows.Count;

                for (int i = 0; i < count; i++)
                {
                    if (i >= windows.Count)
                        break;

                    Window window = windows[i];
                    if (window == null)
                        continue;

                    if (window.Resizing)
                    {
                        window.StopResize();
                        Init.MarkDirtyRect(GetWindowBounds(window));
                    }
                    else if (window.Dragging)
                    {
                        window.StopDrag();
                        Init.MarkDirtyRect(GetWindowBounds(window));
                    }
                }
            }

            wasLeftPressed = isLeftPressed;
            wasRightPressed = isRightPressed;
        }

        private static void UpdateToolTip(Canvas canvas)
        {
            int mx = MouseManager.X;
            int my = MouseManager.Y;
            object? target = null;
            string? text = null;

            if (!MouseManager.LeftButton &&
                !ContainsOpenContextMenu(mx, my) &&
                !NotificationManager.Contains(mx, my, canvas))
            {
                Window? hoveredWindow = GetWindowAtPointer(mx, my);

                if (TaskbarMenu.MenuOpen)
                {
                    target = TaskbarMenu.ToolTipTarget;
                    text = TaskbarMenu.ToolTipText;
                }
                else if (UserManager.IsLoggedIn && Taskbar.ToolTipTarget != null)
                {
                    target = Taskbar.ToolTipTarget;
                    text = Taskbar.ToolTipText;
                }
                else if (hoveredWindow == activeWindow && hoveredControl != null)
                {
                    target = hoveredControl;
                    text = GetToolTipText(hoveredControl);
                }
                else
                {
                    if (hoveredWindow != null)
                    {
                        target = hoveredWindow;
                        if (hoveredWindow.CloseContains(mx, my))
                            text = "Pencereyi kapat";
                        else if (hoveredWindow.MinimizeContains(mx, my))
                            text = "Pencereyi küçült";
                        else if (hoveredWindow.MaximizeContains(mx, my))
                            text = hoveredWindow.IsMaximized ? "Pencereyi geri yükle" : "Pencereyi büyüt";
                    }
                    else
                    {
                        object? desktopTarget = null;
                        string? desktopText = null;
                        if (UserManager.IsLoggedIn &&
                            DesktopManager.TryGetToolTipAt(mx, my, out desktopTarget, out desktopText))
                        {
                            target = desktopTarget;
                            text = desktopText;
                        }
                    }
                }
            }

            ToolTip.UpdateHover(target, text, mx, my, canvas.Width, canvas.Height);
        }

        private static void UpdateControlCursor()
        {
            CursorManager.Reset();
            Control? previousHovered = hoveredControl;
            hoveredControl = null;

            for (int w = 0; w < windows.Count; w++)
            {
                if (windows[w] == null) continue;
                foreach (Control control in windows[w].Controls)
                    ResetControlHover(control);
            }

            if (activeWindow == null || activeWindow.IsMinimized)
            {
                if (previousHovered != null)
                    Init.MarkSceneDirty();
                return;
            }

            int mx = MouseManager.X;
            int my = MouseManager.Y;

            for (int i = activeWindow.Controls.Count - 1; i >= 0; i--)
            {
                Control control = activeWindow.Controls[i];
                if (control == null) continue;

                int absX = activeWindow.X + control.X;
                int absY = activeWindow.Y + Window.TitleBarHeight + activeWindow.ContentTop + control.Y;
                hoveredControl = FindHoveredControl(control, absX, absY, mx, my);
                if (hoveredControl == null) continue;

                if (hoveredControl.Cursor.HasValue)
                    CursorManager.Set(hoveredControl.Cursor.Value);
                break;
            }

            if (!ReferenceEquals(previousHovered, hoveredControl) && activeWindow != null)
            {
                if (previousHovered != null)
                    InvalidateControl(activeWindow, previousHovered);
                if (hoveredControl != null)
                    InvalidateControl(activeWindow, hoveredControl);
            }
        }

        private static void InvalidateControl(Window window, Control control)
        {
            if (!TryFindControlBounds(window, control, out Rectangle bounds))
                return;

            int oldX = control.X;
            int oldY = control.Y;

            control.X = bounds.X;
            control.Y = bounds.Y;

            try
            {
                control.Invalidate();
            }
            finally
            {
                control.X = oldX;
                control.Y = oldY;
            }

            Init.MarkDirtyRect(Rectangle.Inflate(bounds, 2, 2));
        }


        private static bool TryFindControlBounds(Window window, Control target, out Rectangle bounds)
        {
            foreach (Control control in window.Controls)
            {
                int x = window.X + control.X;
                int y = window.Y + Window.TitleBarHeight + window.ContentTop + control.Y;

                if (ReferenceEquals(control, target))
                {
                    bounds = new Rectangle(x, y, control.Width, control.Height);
                    return true;
                }

                if (TryFindNestedControlBounds(control, target, x, y, out bounds))
                    return true;
            }

            bounds = Rectangle.Empty;
            return false;
        }

        private static bool TryFindNestedControlBounds(Control parent, Control target, int parentX, int parentY, out Rectangle bounds)
        {
            IEnumerable<Control> children = parent switch
            {
                Panel panel => panel.Children,
                GroupBox group => group.Children,
                TabControl tabs when tabs.SelectedTab != null => tabs.SelectedTab.Controls,
                _ => Array.Empty<Control>()
            };

            int childParentX = parentX;
            int childParentY = parentY;

            if (parent is TabControl tabControl && tabControl.SelectedTab != null)
            {
                Rectangle body = tabControl.GetBodyRectAt(parentX, parentY);
                childParentX = body.X;
                childParentY = body.Y;
            }

            foreach (Control child in children)
            {
                int x = childParentX + child.X;
                int y = childParentY + child.Y;

                if (ReferenceEquals(child, target))
                {
                    bounds = new Rectangle(x, y, child.Width, child.Height);
                    return true;
                }

                if (TryFindNestedControlBounds(child, target, x, y, out bounds))
                    return true;
            }

            bounds = Rectangle.Empty;
            return false;
        }

        private static void ResetControlHover(Control control)
        {
            if (control == null) return;
            control.Hovered = false;
            control.Pressed = false;

            if (control is Panel panel)
            {
                foreach (Control child in panel.Children)
                    ResetControlHover(child);
            }
            else if (control is GroupBox groupBox)
            {
                foreach (Control child in groupBox.Children)
                    ResetControlHover(child);
            }
            else if (control is TabControl tabs)
            {
                foreach (TabPage page in tabs.Tabs)
                {
                    foreach (Control child in page.Controls)
                        ResetControlHover(child);
                }
            }
        }

        private static Control? FindHoveredControl(Control control, int absX, int absY, int mx, int my)
        {
            if (!control.Visible)
                return null;

            if (control is TabControl tabs && tabs.SelectedTab is TabPage page)
            {
                global::System.Drawing.Rectangle body = tabs.GetBodyRectAt(absX, absY);

                for (int i = page.Controls.Count - 1; i >= 0; i--)
                {
                    Control child = page.Controls[i];
                    Control? hoveredChild = FindHoveredControl(
                        child,
                        body.X + child.X,
                        body.Y + child.Y,
                        mx,
                        my);
                    if (hoveredChild != null)
                    {
                        SetControlHover(control, absX, absY, mx, my);
                        return hoveredChild;
                    }
                }
            }

            else if (control is Panel panel)
            {
                for (int i = panel.Children.Count - 1; i >= 0; i--)
                {
                    Control child = panel.Children[i];
                    Control? hoveredChild = FindHoveredControl(
                        child,
                        absX + child.X,
                        absY + child.Y,
                        mx,
                        my);
                    if (hoveredChild != null)
                    {
                        SetControlHover(control, absX, absY, mx, my);
                        return hoveredChild;
                    }
                }
            }
            else if (control is GroupBox groupBox)
            {
                for (int i = groupBox.Children.Count - 1; i >= 0; i--)
                {
                    Control child = groupBox.Children[i];
                    Control? hoveredChild = FindHoveredControl(
                        child,
                        absX + child.X,
                        absY + child.Y,
                        mx,
                        my);
                    if (hoveredChild != null)
                    {
                        SetControlHover(control, absX, absY, mx, my);
                        return hoveredChild;
                    }
                }
            }

            return SetControlHover(control, absX, absY, mx, my) ? control : null;
        }

        private static bool SetControlHover(Control control, int absX, int absY, int mx, int my)
        {
            int originalX = control.X;
            int originalY = control.Y;
            control.X = absX;
            control.Y = absY;
            bool isHovered;
            try
            {
                isHovered = control.Contains(mx, my);
            }
            finally
            {
                control.X = originalX;
                control.Y = originalY;
            }

            if (isHovered)
            {
                control.Hovered = true;
                control.Pressed = MouseManager.LeftButton;
            }
            return isHovered;
        }

        private static string? GetToolTipText(Control control)
        {
            if (!string.IsNullOrWhiteSpace(control.ToolTipText))
                return control.ToolTipText;

            return control switch
            {
                Button button when !string.IsNullOrWhiteSpace(button.Text) => $"Tıkla: {button.Text}",
                CheckBox checkBox when !string.IsNullOrWhiteSpace(checkBox.Text) => $"Seçeneği aç/kapat: {checkBox.Text}",
                RadioButton radioButton when !string.IsNullOrWhiteSpace(radioButton.Text) => $"Seç: {radioButton.Text}",
                ToggleSwitch toggleSwitch when !string.IsNullOrWhiteSpace(toggleSwitch.Text) => $"Aç/kapat: {toggleSwitch.Text}",
                TextBox => "Metin girişi",
                RichTextBox => "Çok satırlı metin girişi",
                ComboBox => "Listeden seçim yap",
                NumericUpDown => "Değeri artır veya azalt",
                Slider => "Sürükleyerek değeri ayarla",
                ListBox => "Listeden öğe seç",
                TreeView => "Ağaç öğelerini genişlet veya daralt",
                DatePicker => "Tarih seç",
                CalendarControl => "Takvimde tarih seç",
                ColorPicker => "Renk seç",
                ScrollBar => "İçeriği kaydır",
                TabControl => "Sekmeler arasında geçiş yap",
                MenuBar => "Menü seçeneklerini aç",
                DataGrid => "Tablodan satır seç",
                _ => null
            };
        }

        public static void HandleKeyboard()
        {
            if (!KeyboardManager.TryReadKey(out KeyEvent? keyEvent) || keyEvent == null)
                return;

            if (keyEvent.Key == Key.LWin || keyEvent.Key == Key.RWin)
            {
                if (keyEvent.Type == KeyEvent.KeyEventType.Make)
                    ToggleStartMenuFromKeyboard();

                return;
            }

            if (keyEvent.Type != KeyEvent.KeyEventType.Make)
                return;

            Init.MarkSceneDirty();

            bool altDown = (keyEvent.Modifiers & ConsoleModifiers.Alt) != 0;
            if (activeWindow != null && !activeWindow.IsMinimized &&
                altDown && keyEvent.Key == Key.Spacebar)
            {
                Canvas? canvas = Init.canvas;
                if (canvas != null)
                    activeWindow.ToggleSystemMenu(canvas.Width, canvas.Height);
                return;
            }

            if (activeWindow?.HandleContextMenuKey(keyEvent) == true)
                return;

            if (Taskbar.MenuOpen)
            {
                TaskbarMenu.KeyPressed(keyEvent);
                return;
            }

            if (activeWindow == null || activeWindow.IsMinimized)
                return;

            if (activeWindow.App != null && activeWindow.App.OnKeyDown(keyEvent))
                return;

            DispatchKeyToFocused(activeWindow.Controls, keyEvent);
        }

        private static void ToggleStartMenuFromKeyboard()
        {
            if (!UserManager.IsLoggedIn)
                return;

            Taskbar.MenuOpen = !Taskbar.MenuOpen;

            if (Taskbar.MenuOpen)
                activeWindow?.ContextMenu?.Close();

            Init.MarkSceneDirty();
        }

        private static bool DispatchKeyToFocused(IReadOnlyList<Control> controls, KeyEvent keyEvent)
        {
            for (int i = 0; i < controls.Count; i++)
            {
                Control? c = controls[i];
                if (c == null) continue;

                if (c is TextBox textBox && textBox.Focused)
                {
                    textBox.KeyPressed(keyEvent);
                    return true;
                }

                if (c is RichTextBox richTextBox && richTextBox.Focused)
                {
                    richTextBox.KeyPressed(keyEvent);
                    return true;
                }

                if (c is TabControl tabControl && tabControl.Visible)
                {
                    TabPage? page = tabControl.SelectedTab;
                    if (page != null && DispatchKeyToFocused(page.Controls, keyEvent))
                        return true;
                }
                else if (c is Panel panel && DispatchKeyToFocused(panel.Children, keyEvent))
                {
                    return true;
                }
                else if (c is GroupBox groupBox && DispatchKeyToFocused(groupBox.Children, keyEvent))
                {
                    return true;
                }
            }

            return false;
        }
    }
}