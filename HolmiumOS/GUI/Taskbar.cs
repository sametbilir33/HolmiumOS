using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI
{
    public static class Taskbar
    {
        public static bool MenuOpen;
        private static readonly object startTooltipTarget = new object();
        private static readonly object clockTooltipTarget = new object();

        public static object? ToolTipTarget { get; private set; }
        public static string? ToolTipText { get; private set; }
        public static Window? SelectedWindow;

        private static bool lastPressed;
        private static bool lastRightPressed;
        private static bool startHover;
        private static bool clockHover;

        private const int height = 56;
        private const int bottomMargin = 12;
        private const int panelMargin = 16;
        private const int dockPadding = 8;
        private const int startWidth = 88;
        private const int buttonWidth = 40;
        private const int buttonHeight = 40;
        private const int buttonSpacing = 6;
        private const int clockBoxWidth = 92;
        private const int ShadowPadX = 4;
        private const int ShadowPadTop = 2;
        private const int ShadowPadBottom = 6;

        private const float panelRadius = 14f;
        private const float buttonRadius = 9f;

        private static readonly Color ShadowColor = Color.FromArgb(100, 0, 0, 0);
        private static readonly Color PanelBorder = Color.FromArgb(85, 85, 94);
        private static readonly Color PanelColor = Color.FromArgb(35, 35, 39);
        private static readonly Color ButtonColor = Color.FromArgb(45, 45, 50);
        private static readonly Color ButtonHoverColor = Color.FromArgb(60, 60, 67);
        private static readonly Color ButtonPressedColor = Color.FromArgb(27, 27, 31);
        private static readonly Color ButtonBorder = Color.FromArgb(75, 75, 82);
        private static readonly Color ActiveColor = Color.FromArgb(48, 65, 86);
        private static readonly Color ActiveBorder = Color.FromArgb(96, 205, 255);
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color SecondaryTextColor = Color.FromArgb(190, 190, 196);
        private static readonly Color AccentColor = Color.FromArgb(53, 132, 228);
        private static readonly Color DotColor = Color.FromArgb(150, 150, 158);
        private static readonly Color DotMinimizedColor = Color.FromArgb(95, 95, 102);

        private static Canvas? _panelCache;
        private static int _lastPanelWidth = -1;

        private static Canvas? _startNormalCache;
        private static Canvas? _startHoverCache;
        private static Canvas? _startOpenCache;

        private static Canvas? _clockNormalCache;
        private static Canvas? _clockHoverCache;

        private static Canvas? _appBtnNormalCache;
        private static Canvas? _appBtnHoverCache;
        private static Canvas? _appBtnActiveCache;

        private static Canvas? _clockTextCache;
        private static string _lastTimeString = "";
        private static string _lastDateString = "";
        private static Font? _lastClockFont;
        private static int _lastClockFontSize = -1;

        private static int appHover = -1;
        private static int _lastAppCount = -1;
        private static Window? _lastActiveWindow;

        public static int Height => height + bottomMargin;

        public static int StartX(Canvas canvas)
        {
            return panelMargin + dockPadding;
        }

        private static int GetPanelX(int screenWidth)
        {
            return panelMargin;
        }

        private static int GetPanelWidth(int screenWidth)
        {
            return Math.Max(1, screenWidth - panelMargin * 2);
        }

        private static int GetPanelY(int screenHeight)
        {
            return screenHeight - height - bottomMargin;
        }

        private static int GetFontHeightSized(Font font, int size)
        {
            if (font is TrueTypeFont ttf)
                return ttf.GetLineHeight(size);

            return font.Height;
        }

        private static int MeasureTextSized(string text, Font font, int size)
        {
            if (font is TrueTypeFont ttf)
                return ttf.MeasureString(text ?? "", size);

            return font.MeasureString(text ?? "");
        }

        private static void DrawTextSized(Canvas canvas, string text, Font font, int size, Color color, int x, int y)
        {
            if (font is TrueTypeFont ttf)
                canvas.DrawString(text ?? "", ttf, size, color, x, y);
            else
                canvas.DrawString(text ?? "", font, color, x, y);
        }

        private static Canvas BuildButtonCache(int width, int buttonHeight, Color fill, Color border, bool active)
        {
            Canvas cache = new Canvas(width, buttonHeight);
            cache.Clear(Color.Transparent);
            ControlVisuals.BoxCached(cache, 0, 0, width, buttonHeight, fill, border, buttonRadius);

            if (active && width > 32 && buttonHeight > 8)
                ControlVisuals.BoxCached(cache, (width - 28) / 2, buttonHeight - 6, 28, 3, AccentColor, AccentColor, 1.5f);

            return cache;
        }

        private static Canvas BuildStartCache(Color fill, Color border, string text)
        {
            Canvas cache = BuildButtonCache(startWidth, buttonHeight, fill, border, false);
            Font font = FontManager.UiFont;
            int textWidth = font is TrueTypeFont ttf ? ttf.MeasureString(text, FontManager.UiFontSize) : font.MeasureString(text);
            int textHeight = font is TrueTypeFont trueTypeFont ? trueTypeFont.GetLineHeight(FontManager.UiFontSize) : font.Height;
            ControlVisuals.TextAt(cache, text, TextColor, (startWidth - textWidth) / 2, (buttonHeight - textHeight) / 2);
            return cache;
        }

        private static void EnsureButtonCaches()
        {
            if (_startNormalCache == null)
                _startNormalCache = BuildStartCache(ButtonColor, ButtonBorder, "Uygulamalar");

            if (_startHoverCache == null)
                _startHoverCache = BuildStartCache(ButtonHoverColor, ButtonBorder, "Uygulamalar");

            if (_startOpenCache == null)
                _startOpenCache = BuildStartCache(ActiveColor, ActiveBorder, "Uygulamalar");

            _clockNormalCache ??= BuildButtonCache(clockBoxWidth, buttonHeight, ButtonColor, ButtonBorder, false);
            _clockHoverCache ??= BuildButtonCache(clockBoxWidth, buttonHeight, ButtonHoverColor, ButtonBorder, false);

            _appBtnNormalCache ??= BuildButtonCache(buttonWidth, buttonHeight, ButtonColor, ButtonBorder, false);
            _appBtnHoverCache ??= BuildButtonCache(buttonWidth, buttonHeight, ButtonHoverColor, ButtonBorder, false);
            _appBtnActiveCache ??= BuildButtonCache(buttonWidth, buttonHeight, ActiveColor, ActiveBorder, true);
        }

        private static void RebuildPanelCache(int panelWidth)
        {
            int cacheWidth = panelWidth + ShadowPadX * 2;
            int cacheHeight = height + ShadowPadTop + ShadowPadBottom;

            if (_panelCache == null || _panelCache.Width != cacheWidth || _panelCache.Height != cacheHeight)
                _panelCache = new Canvas(cacheWidth, cacheHeight);

            _panelCache.Clear(Color.Transparent);

            ControlVisuals.BoxCached(_panelCache, ShadowPadX, ShadowPadTop + 3, panelWidth, height, ShadowColor, ShadowColor, panelRadius);
            ControlVisuals.BoxCached(_panelCache, ShadowPadX, ShadowPadTop, panelWidth, height, PanelColor, PanelBorder, panelRadius);

            int separatorX = ShadowPadX + dockPadding + startWidth + 10;
            _panelCache.DrawLine(PanelBorder, separatorX, ShadowPadTop + 12, separatorX, ShadowPadTop + height - 12);

            _lastPanelWidth = panelWidth;
        }

        private static void EnsureClockTextCache()
        {
            DateTime now = DateTime.Now;
            string timeString = $"{now.Hour:D2}:{now.Minute:D2}";
            string dateString = $"{now.Day:D2}.{now.Month:D2}.{now.Year}";
            Font font = FontManager.UiFont;
            int fontSize = FontManager.UiFontSize;

            if (_clockTextCache != null && _lastTimeString == timeString && _lastDateString == dateString && _lastClockFont == font && _lastClockFontSize == fontSize)
                return;

            _clockTextCache = new Canvas(clockBoxWidth, buttonHeight);
            _clockTextCache.Clear(Color.Transparent);

            const int timeSize = 16;
            const int dateSize = 12;

            int timeHeight = GetFontHeightSized(font, timeSize);
            int dateHeight = GetFontHeightSized(font, dateSize);
            int blockY = (buttonHeight - (timeHeight + dateHeight)) / 2;

            int timeWidth = MeasureTextSized(timeString, font, timeSize);
            int dateWidth = MeasureTextSized(dateString, font, dateSize);

            DrawTextSized(_clockTextCache, timeString, font, timeSize, TextColor, (clockBoxWidth - timeWidth) / 2, blockY);
            DrawTextSized(_clockTextCache, dateString, font, dateSize, SecondaryTextColor, (clockBoxWidth - dateWidth) / 2, blockY + timeHeight);

            _lastTimeString = timeString;
            _lastDateString = dateString;
            _lastClockFont = font;
            _lastClockFontSize = fontSize;
        }

        private static void SyncSelectedWindow()
        {
            Window? active = WindowManager.activeWindow;

            if (active != null && !active.IsMinimized)
            {
                SelectedWindow = active;
                _lastActiveWindow = active;
                return;
            }

            if (active != _lastActiveWindow)
            {
                _lastActiveWindow = active;
                SelectedWindow = null;
            }

            if (SelectedWindow != null && SelectedWindow.IsMinimized)
                SelectedWindow = null;
        }

        private static bool IsWindowOpen(Window window)
        {
            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                var app = AppManager.apps[i];
                if (app != null && app.Window == window)
                    return true;
            }

            return false;
        }

        public static void Draw(Canvas canvas)
        {
            if (canvas == null) return;

            int screenWidth = (int)canvas.Mode.Width;
            int screenHeight = (int)canvas.Mode.Height;
            int panelX = GetPanelX(screenWidth);
            int panelY = GetPanelY(screenHeight);
            int panelWidth = GetPanelWidth(screenWidth);

            if (_panelCache == null || _lastPanelWidth != panelWidth)
                RebuildPanelCache(panelWidth);

            EnsureButtonCaches();
            EnsureClockTextCache();
            SyncSelectedWindow();

            if (_panelCache != null)
                canvas.DrawCanvas(_panelCache, panelX - ShadowPadX, panelY - ShadowPadTop);

            int buttonY = panelY + (height - buttonHeight) / 2;
            int startX = panelX + dockPadding;

            Canvas? startCache = MenuOpen ? _startOpenCache : startHover ? _startHoverCache : _startNormalCache;
            if (startCache != null)
                canvas.DrawCanvas(startCache, startX, buttonY);

            int separatorX = startX + startWidth + 10;
            int clockX = panelX + panelWidth - clockBoxWidth - dockPadding;
            int currentButtonX = separatorX + 10;
            int maxButtonAllowedX = clockX - 10;

            int appCount = AppManager.apps.Count;
            if (_lastAppCount != appCount)
            {
                _lastAppCount = appCount;
                if (appHover >= appCount)
                    appHover = -1;
            }

            for (int i = 0; i < appCount; i++)
            {
                var app = AppManager.apps[i];
                if (app == null || app.Window == null)
                    continue;

                if (currentButtonX + buttonWidth > maxButtonAllowedX)
                    break;

                Window win = app.Window;
                bool active = SelectedWindow == win && !win.IsMinimized;

                Canvas? buttonCache = active ? _appBtnActiveCache : appHover == i ? _appBtnHoverCache : _appBtnNormalCache;
                if (buttonCache != null)
                    canvas.DrawCanvas(buttonCache, currentButtonX, buttonY);

                if (!active)
                {
                    Color dotColor = win.IsMinimized ? DotMinimizedColor : DotColor;
                    ControlVisuals.BoxCached(canvas, currentButtonX + (buttonWidth - 6) / 2, buttonY + buttonHeight - 7, 6, 3, dotColor, dotColor, 1.5f);
                }

                const int iconSize = 24;
                app.Icon.Draw(canvas, currentButtonX + 8, buttonY + (buttonHeight - iconSize) / 2, iconSize);

                currentButtonX += buttonWidth + buttonSpacing;
            }

            Canvas? clockCache = clockHover ? _clockHoverCache : _clockNormalCache;
            if (clockCache != null)
                canvas.DrawCanvas(clockCache, clockX, buttonY);

            if (_clockTextCache != null)
                canvas.DrawCanvas(_clockTextCache, clockX, buttonY);

            if (MenuOpen)
                TaskbarMenu.Draw(canvas);
        }

        public static bool ContainsClock(int mx, int my, Canvas canvas)
        {
            if (canvas == null) return false;

            int screenWidth = (int)canvas.Mode.Width;
            int screenHeight = (int)canvas.Mode.Height;
            int panelX = GetPanelX(screenWidth);
            int panelY = GetPanelY(screenHeight);
            int panelWidth = GetPanelWidth(screenWidth);
            int clockX = panelX + panelWidth - clockBoxWidth - dockPadding;
            int clockY = panelY + (height - buttonHeight) / 2;

            return mx >= clockX && mx < clockX + clockBoxWidth && my >= clockY && my < clockY + buttonHeight;
        }

        public static void UpdateMouse(Canvas canvas)
        {
            if (canvas == null) return;

            int mx = MouseManager.X;
            int my = MouseManager.Y;
            bool leftPressed = MouseManager.LeftButton;
            bool rightPressed = MouseManager.RightButton;

            if (WindowManager.ContainsOpenContextMenu(mx, my))
            {
                lastPressed = leftPressed;
                lastRightPressed = rightPressed;
                return;
            }

            int screenWidth = (int)canvas.Mode.Width;
            int screenHeight = (int)canvas.Mode.Height;
            int panelX = GetPanelX(screenWidth);
            int panelY = GetPanelY(screenHeight);
            int panelWidth = GetPanelWidth(screenWidth);

            int startX = panelX + dockPadding;
            int separatorX = startX + startWidth + 10;
            int clockX = panelX + panelWidth - clockBoxWidth - dockPadding;
            int buttonY = panelY + (height - buttonHeight) / 2;

            bool oldStartHover = startHover;
            bool oldClockHover = clockHover;

            startHover = mx >= startX && mx < startX + startWidth && my >= buttonY && my < buttonY + buttonHeight;
            clockHover = mx >= clockX && mx < clockX + clockBoxWidth && my >= buttonY && my < buttonY + buttonHeight;

            int newAppHover = -1;
            int hitX = separatorX + 10;

            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                var app = AppManager.apps[i];
                if (app == null || app.Window == null)
                    continue;

                if (hitX + buttonWidth > clockX - 10)
                    break;

                if (mx >= hitX && mx < hitX + buttonWidth && my >= buttonY && my < buttonY + buttonHeight)
                {
                    newAppHover = i;
                    break;
                }

                hitX += buttonWidth + buttonSpacing;
            }

            bool hoverChanged = oldStartHover != startHover || oldClockHover != clockHover || newAppHover != appHover;

            if (newAppHover != appHover)
                appHover = newAppHover;

            if (hoverChanged)
                Init.MarkSceneDirty();

            if (MenuOpen)
                TaskbarMenu.UpdateHover(mx, my);

            UpdateToolTipTarget(newAppHover);

            bool pressed = leftPressed;

            if (rightPressed && !lastRightPressed && my >= canvas.Height - Height)
            {
                MenuOpen = false;
                Init.MarkSceneDirty();
                lastRightPressed = rightPressed;
                lastPressed = pressed;
                return;
            }

            lastRightPressed = rightPressed;

            if (pressed && !lastPressed)
            {
                if (startHover)
                {
                    MenuOpen = !MenuOpen;
                    if (MenuOpen)
                        WindowManager.activeWindow?.ContextMenu?.Close();

                    Init.MarkSceneDirty();
                }
                else
                {
                    int currentButtonX = separatorX + 10;
                    bool clickedWindow = false;

                    for (int i = 0; i < AppManager.apps.Count; i++)
                    {
                        var app = AppManager.apps[i];
                        if (app == null || app.Window == null)
                            continue;

                        if (currentButtonX + buttonWidth > clockX - 10)
                            break;

                        if (mx >= currentButtonX && mx < currentButtonX + buttonWidth && my >= buttonY && my < buttonY + buttonHeight)
                        {
                            Window win = app.Window;

                            if (win.IsMinimized)
                            {
                                WindowManager.Restore(win);
                                WindowManager.Focus(win);
                                SelectedWindow = win;
                            }
                            else if (WindowManager.activeWindow == win)
                            {
                                WindowManager.Minimize(win);
                                SelectedWindow = null;
                            }
                            else
                            {
                                WindowManager.Focus(win);
                                SelectedWindow = win;
                            }

                            MenuOpen = false;
                            clickedWindow = true;
                            Init.MarkSceneDirty();
                            break;
                        }

                        currentButtonX += buttonWidth + buttonSpacing;
                    }

                    if (!clickedWindow && MenuOpen)
                    {
                        if (TaskbarMenu.IsInside(mx, my))
                            TaskbarMenu.Click(mx, my);
                        else
                            MenuOpen = false;

                        Init.MarkSceneDirty();
                    }
                }
            }

            lastPressed = pressed;
        }

        private static void UpdateToolTipTarget(int hoveredAppIndex)
        {
            ToolTipTarget = null;
            ToolTipText = null;

            if (MenuOpen)
                return;

            if (startHover)
            {
                ToolTipTarget = startTooltipTarget;
                ToolTipText = "Uygulamalar menüsünü aç";
                return;
            }

            if (clockHover)
            {
                ToolTipTarget = clockTooltipTarget;
                ToolTipText = "Takvimi ve saati aç";
                return;
            }

            if (hoveredAppIndex >= 0 && hoveredAppIndex < AppManager.apps.Count)
            {
                Window? window = AppManager.apps[hoveredAppIndex]?.Window;
                if (window != null)
                {
                    ToolTipTarget = window;
                    ToolTipText = $"Pencereye geç: {window.Title}";
                }
            }
        }
    }
}