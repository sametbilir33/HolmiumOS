using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI
{
    public static class Taskbar
    {
        public static bool MenuOpen;
        private static readonly object startTooltipTarget = new object();
        private static readonly object clockTooltipTarget = new object();
        public static object? ToolTipTarget { get; private set; }
        public static string? ToolTipText { get; private set; }

        // Taskbar'dan seçilen / aktif olan pencere. Kapanınca veya minimize olunca null olur.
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
        private const float panelRadius = 14f;
        private const float buttonRadius = 9f;

        private const int ShadowPadX = 4;
        private const int ShadowPadTop = 2;
        private const int ShadowPadBottom = 6;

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

        private static Canvas? _startCache;
        private static bool _lastStartHover;
        private static bool _lastMenuOpen;

        private static Canvas? _clockCache;
        private static bool _lastClockHover;

        private static Canvas? _appBtnNormalCache;
        private static Canvas? _appBtnActiveCache;
        private static Canvas? _appBtnHoverCache;
        private static int appHover = -1;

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

        private static int MeasureText(string text, Font font)
        {
            if (font is TrueTypeFont trueTypeFont)
                return trueTypeFont.MeasureString(text ?? "", FontManager.UiFontSize);

            return font.MeasureString(text ?? "");
        }

        private static int GetFontHeight(Font font)
        {
            if (font is TrueTypeFont trueTypeFont)
                return trueTypeFont.GetLineHeight(FontManager.UiFontSize);

            return font.Height;
        }

        private static void DrawText(Canvas canvas, string text, Font font, Color color, int x, int y)
        {
            if (font is TrueTypeFont trueTypeFont)
                canvas.DrawString(text ?? "", trueTypeFont, FontManager.UiFontSize, color, x, y);
            else
                canvas.DrawString(text ?? "", font, color, x, y);
        }

        private static int MeasureTextSized(string text, Font font, int size)
        {
            if (font is TrueTypeFont ttf)
                return ttf.MeasureString(text ?? "", size);

            return font.MeasureString(text ?? "");
        }

        private static int GetFontHeightSized(Font font, int size)
        {
            if (font is TrueTypeFont ttf)
                return ttf.GetLineHeight(size);

            return font.Height;
        }

        private static void DrawTextSized(Canvas canvas, string text, Font font, int size, Color color, int x, int y)
        {
            if (font is TrueTypeFont ttf)
                canvas.DrawString(text ?? "", ttf, size, color, x, y);
            else
                canvas.DrawString(text ?? "", font, color, x, y);
        }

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

        private static void FillRoundedRectAA(Canvas canvas, Color color, int x, int y, int width, int rectHeight, float radius)
        {
            if (canvas == null || width <= 0 || rectHeight <= 0) return;

            radius = Math.Max(0f, Math.Min(radius, Math.Min(width, rectHeight) / 2f));
            if (radius <= 0.5f)
            {
                canvas.DrawFilledRectangle(color, x, y, width, rectHeight);
                return;
            }

            int rCeil = (int)Math.Ceiling(radius);

            int midX = x + rCeil;
            int midW = width - rCeil * 2;
            if (midW > 0)
                canvas.DrawFilledRectangle(color, midX, y, midW, rectHeight);

            int midY = y + rCeil;
            int midH = rectHeight - rCeil * 2;
            if (midH > 0)
            {
                canvas.DrawFilledRectangle(color, x, midY, rCeil, midH);
                canvas.DrawFilledRectangle(color, x + width - rCeil, midY, rCeil, midH);
            }

            DrawCornerFillAA(canvas, color, x + radius, y + radius, radius, -1, -1);
            DrawCornerFillAA(canvas, color, x + width - radius, y + radius, radius, 1, -1);
            DrawCornerFillAA(canvas, color, x + radius, y + rectHeight - radius, radius, -1, 1);
            DrawCornerFillAA(canvas, color, x + width - radius, y + rectHeight - radius, radius, 1, 1);
        }

        private static void DrawRoundedOutlineAA(Canvas canvas, Color color, int x, int y, int width, int rectHeight, float radius, float thickness = 1f)
        {
            if (canvas == null || width <= 0 || rectHeight <= 0) return;

            radius = Math.Max(1f, Math.Min(radius, Math.Min(width, rectHeight) / 2f));
            float innerR = Math.Max(0f, radius - thickness);
            int rCeil = (int)Math.Ceiling(radius);
            int t = Math.Max(1, (int)Math.Round(thickness));

            if (width - rCeil * 2 > 0)
            {
                for (int i = 0; i < t; i++)
                {
                    canvas.DrawLine(color, x + rCeil, y + i, x + width - rCeil - 1, y + i);
                    canvas.DrawLine(color, x + rCeil, y + rectHeight - 1 - i, x + width - rCeil - 1, y + rectHeight - 1 - i);
                }
            }

            if (rectHeight - rCeil * 2 > 0)
            {
                for (int i = 0; i < t; i++)
                {
                    canvas.DrawLine(color, x + i, y + rCeil, x + i, y + rectHeight - rCeil - 1);
                    canvas.DrawLine(color, x + width - 1 - i, y + rCeil, x + width - 1 - i, y + rectHeight - rCeil - 1);
                }
            }

            DrawCornerRingAA(canvas, color, x + radius, y + radius, radius, innerR, -1, -1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + radius, radius, innerR, 1, -1);
            DrawCornerRingAA(canvas, color, x + radius, y + rectHeight - radius, radius, innerR, -1, 1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + rectHeight - radius, radius, innerR, 1, 1);
        }

        private static void RebuildPanelCache(int panelWidth)
        {
            int cacheW = panelWidth + ShadowPadX * 2;
            int cacheH = height + ShadowPadTop + ShadowPadBottom;

            if (_panelCache == null || _panelCache.Width != cacheW || _panelCache.Height != cacheH)
                _panelCache = new Canvas(cacheW, cacheH);

            _panelCache.Clear(Color.Transparent);

            int px = ShadowPadX;
            int py = ShadowPadTop;

            FillRoundedRectAA(_panelCache, ShadowColor, px, py + 3, panelWidth, height, panelRadius);
            FillRoundedRectAA(_panelCache, PanelColor, px, py, panelWidth, height, panelRadius);
            DrawRoundedOutlineAA(_panelCache, PanelBorder, px, py, panelWidth, height, panelRadius, 1f);

            int separatorX = px + dockPadding + startWidth + 10;
            _panelCache.DrawLine(PanelBorder, separatorX, py + 12, separatorX, py + height - 12);

            _lastPanelWidth = panelWidth;
        }

        private static Canvas BuildButtonBoxCache(int w, int h, bool hovered, bool pressed, bool active)
        {
            Canvas box = new Canvas(w, h);
            box.Clear(Color.Transparent);

            Color fill = active ? ActiveColor : pressed ? ButtonPressedColor : hovered ? ButtonHoverColor : ButtonColor;
            Color border = active ? ActiveBorder : ButtonBorder;

            FillRoundedRectAA(box, fill, 0, 0, w, h, buttonRadius);
            DrawRoundedOutlineAA(box, border, 0, 0, w, h, buttonRadius, active ? 2f : 1f);

            if (active && w > 32 && h > 8)
                FillRoundedRectAA(box, AccentColor, (w - 28) / 2, h - 6, 28, 3, 1.5f);

            return box;
        }

        private static void EnsureButtonCaches()
        {
            if (_startCache == null || _lastStartHover != startHover || _lastMenuOpen != MenuOpen)
            {
                _startCache = BuildButtonBoxCache(startWidth, buttonHeight, startHover, false, MenuOpen);
                _lastStartHover = startHover;
                _lastMenuOpen = MenuOpen;
            }

            if (_clockCache == null || _lastClockHover != clockHover)
            {
                _clockCache = BuildButtonBoxCache(clockBoxWidth, buttonHeight, clockHover, false, false);
                _lastClockHover = clockHover;
            }

            _appBtnNormalCache ??= BuildButtonBoxCache(buttonWidth, buttonHeight, false, false, false);
            _appBtnActiveCache ??= BuildButtonBoxCache(buttonWidth, buttonHeight, false, false, true);
            _appBtnHoverCache ??= BuildButtonBoxCache(buttonWidth, buttonHeight, true, false, false);
        }

        public static void Draw(Canvas canvas)
        {
            if (canvas == null) return;

            Font font = FontManager.UiFont;
            int fontHeight = GetFontHeight(font);
            int screenWidth = (int)canvas.Mode.Width;
            int screenHeight = (int)canvas.Mode.Height;

            int panelX = GetPanelX(screenWidth);
            int panelY = GetPanelY(screenHeight);
            int panelWidth = GetPanelWidth(screenWidth);

            if (_panelCache == null || _lastPanelWidth != panelWidth)
                RebuildPanelCache(panelWidth);

            EnsureButtonCaches();

            if (_panelCache != null)
                canvas.DrawCanvas(_panelCache, panelX - ShadowPadX, panelY - ShadowPadTop);

            int startY = panelY + (height - buttonHeight) / 2;
            int startX = panelX + dockPadding;

            if (_startCache != null)
                canvas.DrawCanvas(_startCache, startX, startY);

            string startText = startWidth >= MeasureText("Uygulamalar", font) + 12 ? "Uygulamalar" : "Menu";
            int startTextWidth = MeasureText(startText, font);

            DrawText(canvas, startText, font, TextColor, startX + (startWidth - startTextWidth) / 2, startY + (buttonHeight - fontHeight) / 2);

            int separatorX = startX + startWidth + 10;
            int clockX = panelX + panelWidth - clockBoxWidth - dockPadding;
            int clockY = startY;

            int currentButtonX = separatorX + 10;
            int maxButtonAllowedX = clockX - 10;

            // Seçili pencere kapandıysa veya minimize olduysa referansı düşür
            if (SelectedWindow != null)
            {
                bool stillOpen = false;
                for (int i = 0; i < AppManager.apps.Count; i++)
                {
                    var a = AppManager.apps[i];
                    if (a != null && a.Window == SelectedWindow) { stillOpen = true; break; }
                }

                if (!stillOpen || SelectedWindow.IsMinimized)
                    SelectedWindow = null;
            }

            // Dışarıdan (pencereye tıklayarak) focus değiştiyse taskbar'ı senkronla
            if (WindowManager.activeWindow != null && !WindowManager.activeWindow.IsMinimized)
                SelectedWindow = WindowManager.activeWindow;

            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                var app = AppManager.apps[i];

                if (app == null || app.Window == null)
                    continue;

                if (currentButtonX + buttonWidth > maxButtonAllowedX)
                    break;

                var win = app.Window;
                bool active = SelectedWindow == win && !win.IsMinimized;

                Canvas? btnCache = active ? _appBtnActiveCache : (appHover == i ? _appBtnHoverCache : _appBtnNormalCache);
                if (btnCache != null)
                    canvas.DrawCanvas(btnCache, currentButtonX, startY);

                if (!active)
                    FillRoundedRectAA(canvas, win.IsMinimized ? DotMinimizedColor : DotColor,
                        currentButtonX + (buttonWidth - 6) / 2, startY + buttonHeight - 7, 6, 3, 1.5f);

                const int appIconSize = 24;
                app.Icon.Draw(canvas, currentButtonX + 8, startY + (buttonHeight - appIconSize) / 2, appIconSize);

                currentButtonX += buttonWidth + buttonSpacing;
            }

            if (_clockCache != null)
                canvas.DrawCanvas(_clockCache, clockX, clockY);

            DateTime now = DateTime.Now;
            string timeString = $"{now.Hour:D2}:{now.Minute:D2}";
            string dateString = $"{now.Day:D2}.{now.Month:D2}.{now.Year}";

            const int timeSize = 16;
            const int dateSize = 12;

            int timeH = GetFontHeightSized(font, timeSize);
            int dateH = GetFontHeightSized(font, dateSize);
            int blockY = clockY + (buttonHeight - (timeH + dateH)) / 2;

            int timeWidth = MeasureTextSized(timeString, font, timeSize);
            int dateWidth = MeasureTextSized(dateString, font, dateSize);

            DrawTextSized(canvas, timeString, font, timeSize, TextColor, clockX + (clockBoxWidth - timeWidth) / 2, blockY);
            DrawTextSized(canvas, dateString, font, dateSize, SecondaryTextColor, clockX + (clockBoxWidth - dateWidth) / 2, blockY + timeH);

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

            int screenWidth = canvas.Mode.Width;
            int screenHeight = canvas.Mode.Height;

            int panelX = GetPanelX(screenWidth);
            int panelY = GetPanelY(screenHeight);
            int panelWidth = GetPanelWidth(screenWidth);

            int startX = panelX + dockPadding;
            int separatorX = startX + startWidth + 10;
            int clockX = panelX + panelWidth - clockBoxWidth - dockPadding;
            int buttonY = panelY + (height - buttonHeight) / 2;

            startHover = mx >= startX && mx < startX + startWidth && my >= buttonY && my < buttonY + buttonHeight;
            clockHover = mx >= clockX && mx < clockX + clockBoxWidth && my >= buttonY && my < buttonY + buttonHeight;

            int newAppHover = -1;
            int hx = separatorX + 10;

            for (int i = 0; i < AppManager.apps.Count; i++)
            {
                var a = AppManager.apps[i];
                if (a == null || a.Window == null) continue;
                if (hx + buttonWidth > clockX - 10) break;

                if (mx >= hx && mx < hx + buttonWidth && my >= buttonY && my < buttonY + buttonHeight)
                {
                    newAppHover = i;
                    break;
                }

                hx += buttonWidth + buttonSpacing;
            }

            if (newAppHover != appHover)
            {
                appHover = newAppHover;
                Init.MarkSceneDirty();
            }

            if (MenuOpen)
                TaskbarMenu.UpdateHover(mx, my);

            UpdateToolTipTarget(newAppHover);

            bool pressed = leftPressed;

            if (rightPressed && !lastRightPressed && my >= canvas.Height - Height)
            {
                // Placeholder: Taskbar ayarları sağ tık menüsü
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
                            var win = app.Window;

                            if (win.IsMinimized)
                            {
                                WindowManager.Restore(win);   // önce restore
                                WindowManager.Focus(win);     // sonra öne getir
                                SelectedWindow = win;
                            }
                            else if (WindowManager.activeWindow == win)
                            {
                                WindowManager.Minimize(win);  // zaten aktifse minimize
                                SelectedWindow = null;
                            }
                            else
                            {
                                WindowManager.Focus(win);     // focus + kenarlık yeni butona geçer
                                SelectedWindow = win;
                            }

                            MenuOpen = false;
                            clickedWindow = true;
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
