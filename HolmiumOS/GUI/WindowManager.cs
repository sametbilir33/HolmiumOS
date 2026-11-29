using System;
using System.Collections.Generic;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Apps;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI
{
    public static class WindowManager
    {
        private static List<Window> windows = new List<Window>();
        public static Window? activeWindow;
        private static bool wasLeftPressed = false;
        private static bool wasRightPressed = false;

        public static void Add(Window window)
        {
            windows.Add(window);
            Focus(window);
            Init.MarkSceneDirty();
        }

        public static void Remove(Window window)
        {
            window.Menu?.Close();

            if (activeWindow == window)
                activeWindow = null;

            if (Taskbar.SelectedWindow == window)
                Taskbar.SelectedWindow = null;

            windows.Remove(window);
            AppManager.Close(window.App);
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

        public static void UpdateMouse(Canvas canvas)
        {
            UpdateControlCursor();

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool isLeftPressed = MouseManager.LeftButton;
            bool isRightPressed = MouseManager.RightButton;

            bool menuConsumed = activeWindow != null && activeWindow.UpdateInput();

            if (isRightPressed && !wasRightPressed)
            {
                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    if (i >= windows.Count)
                        break;

                    Window window = windows[i];
                    if (window == null || window.IsMinimized)
                        continue;

                    if (window.Contains(mx, my))
                    {
                        Focus(window);

                        wasLeftPressed = isLeftPressed;
                        wasRightPressed = isRightPressed;
                        return;
                    }
                }
            }

            if (isLeftPressed && !wasLeftPressed && !menuConsumed)
            {
                if (Taskbar.ContainsClock(mx, my, canvas))
                {
                    AppManager.Run<Apps.CalendarClock>(50, 50);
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

                    if (window.CloseContains(mx, my))
                    {
                        Remove(window);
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

                    if (window.ResizeContains(mx, my))
                    {
                        Focus(window);
                        window.StartResize(mx, my);
                        Init.MarkSceneDirty();
                        wasLeftPressed = isLeftPressed;
                        wasRightPressed = isRightPressed;
                        return;
                    }

                    if (window.Contains(mx, my))
                    {
                        Focus(window);

                        if (window.TitleContains(mx, my))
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
                        window.Resize(mx, my, canvas);
                        Init.MarkSceneDirty();
                    }
                    else if (window.Dragging)
                    {
                        window.Drag(mx, my, canvas);
                        Init.MarkSceneDirty();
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
                        Init.MarkSceneDirty();
                    }
                    else if (window.Dragging)
                    {
                        window.StopDrag();
                        Init.MarkSceneDirty();
                    }
                }
            }

            wasLeftPressed = isLeftPressed;
            wasRightPressed = isRightPressed;
        }

        private static void UpdateControlCursor()
        {
            CursorManager.Reset();

            for (int w = 0; w < windows.Count; w++)
            {
                for (int c = 0; c < windows[w].Controls.Count; c++)
                {
                    Control control = windows[w].Controls[c];

                    if (control == null)
                        continue;

                    control.Hovered = false;
                    control.Pressed = false;
                }
            }

            if (activeWindow == null || activeWindow.IsMinimized)
                return;

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;

            int count = activeWindow.Controls.Count;

            for (int i = count - 1; i >= 0; i--)
            {
                Control control = activeWindow.Controls[i];

                if (control == null || !control.Visible)
                    continue;

                int absX = activeWindow.X + control.X;
                int absY = activeWindow.Y + Window.TitleBarHeight + activeWindow.ContentTop + control.Y;

                bool isHovered =
                    mx >= absX &&
                    mx <= absX + control.Width &&
                    my >= absY &&
                    my <= absY + control.Height;

                if (!isHovered)
                    continue;

                control.Hovered = true;
                control.Pressed = MouseManager.LeftButton;

                if (control.Cursor.HasValue)
                {
                    CursorManager.Set(control.Cursor.Value);
                }

                break;
            }
        }

        public static void HandleKeyboard()
        {
            if (!KeyboardManager.TryReadKey(out KeyEvent? keyEvent) || keyEvent == null)
                return;

            Init.MarkSceneDirty();

            if (Taskbar.MenuOpen)
            {
                TaskbarMenu.KeyPressed(keyEvent);
                return;
            }

            if (activeWindow == null || activeWindow.IsMinimized)
                return;

            int count = activeWindow.Controls.Count;

            for (int i = 0; i < count; i++)
            {
                var control = activeWindow.Controls[i];

                if (control is TextBox textBox && textBox.Focused)
                {
                    textBox.KeyPressed(keyEvent);
                    break;
                }

                if (control is RichTextBox richTextBox && richTextBox.Focused)
                {
                    richTextBox.KeyPressed(keyEvent);
                    break;
                }
            }
        }
    }
}