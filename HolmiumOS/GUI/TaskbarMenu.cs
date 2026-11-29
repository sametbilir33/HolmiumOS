using System;
using System.Drawing;
using Cosmos.Kernel.System;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;
using HolmiumOS.Shell;

namespace HolmiumOS.GUI
{
    public static class TaskbarMenu
    {
        public static bool MenuOpen;

        private const int menuWidth = 420;
        private const int menuHeight = 548;
        private const int ChipY = 102;
        private const int ChipHeight = 26;
        private const int ChipGap = 6;
        private const int menuMargin = 12;

        private const int tileSize = 104;
        private const int tileSpacing = 4;
        private const int gridColumns = 3;

        private const int searchHeight = 40;
        private const int footerHeight = 70;

        private const float menuRadius = 12f;
        private const float searchRadius = 8f;
        private const float tileRadius = 8f;
        private const float iconRadius = 9f;
        private const float powerRadius = 8f;

        private const int ShadowPadX = 4;
        private const int ShadowPadTop = 2;
        private const int ShadowPadBottom = 6;

        private static int hoveredIndex = -1;
        private static string searchText = "";
        private static bool searchFocused;
        private static readonly string[] Categories = { "Tümü", "Sistem", "Araçlar", "Eğlence" };
        private static int selectedCategory = 0;
        private static readonly Color BackgroundColor = Color.FromArgb(35, 35, 39);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color ActiveBorderColor = Color.FromArgb(96, 205, 255);
        private static readonly Color TileColor = Color.FromArgb(42, 42, 47);
        private static readonly Color HoverColor = Color.FromArgb(58, 58, 65);
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color SecondaryTextColor = Color.FromArgb(175, 175, 182);
        private static readonly Color AccentColor = Color.FromArgb(53, 132, 228);
        private static readonly Color SeparatorColor = Color.FromArgb(70, 70, 77);
        private static readonly Color SearchColor = Color.FromArgb(27, 27, 31);
        private static readonly Color ShadowColor = Color.FromArgb(100, 0, 0, 0);

        private static Canvas? _menuCache;
        private static Canvas? _searchCache;
        private static bool _lastSearchFocused;

        private static Canvas? _tileNormalCache;
        private static Canvas? _tileHoverCache;

        private static Canvas? _powerNormalCache;
        private static Canvas? _powerHoverCache;

        private class MenuItem
        {
            public string Text;
            public string Category;
            public Action Execute;

            public MenuItem(string text, string category, Action execute)
            {
                Text = text;
                Category = category;
                Execute = execute;
            }
        }

        private static readonly MenuItem[] Items =
        {
            new MenuItem("Hakkında", "Sistem", LaunchAbout),
            new MenuItem("Dosya Yöneticisi", "Sistem", LaunchFileManager),
            new MenuItem("Görev Yöneticisi", "Sistem", LaunchTaskManager),
            new MenuItem("Hesap Makinesi", "Araçlar", LaunchCalculator),
            new MenuItem("Not Defteri", "Araçlar", LaunchNotepad),
            new MenuItem("Bad Apple!!", "Eğlence", LaunchBadApple),
            new MenuItem("Kontrol Vitrini", "Eğlence", LaunchShowcase)
        };

        private static void LaunchAbout() => AppManager.Run<Apps.About>(70, 70);

        private static void LaunchShowcase() => AppManager.Run<Apps.Showcase>(70, 70);

        private static void LaunchFileManager()
        {
            var app = new Apps.FileManager(UserManager.HomeDirectory);
            AppManager.Run(app);
        }

        private static void LaunchCalculator() => AppManager.Run<Apps.Calculator>(50, 50);

        private static void LaunchNotepad()
        {
            var app = new Apps.Notepad(null);
            AppManager.Run(app);
        }

        private static void LaunchBadApple() => AppManager.Run<Apps.BadApple>(40, 40);
        private static void LaunchTaskManager() => AppManager.Run<Apps.TaskManager>(80, 60);

        private static void Reboot() => Power.Reboot();
        private static void Shutdown() => Power.Shutdown();

        private static int GetMenuX(Canvas canvas)
        {
            return menuMargin;
        }

        private static int GetMenuY(Canvas canvas)
        {
            return (int)canvas.Mode.Height - Taskbar.Height - menuHeight - 12;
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

        private static void EnsureCaches()
        {
            if (_menuCache == null)
            {
                int cacheW = menuWidth + ShadowPadX * 2;
                int cacheH = menuHeight + ShadowPadTop + ShadowPadBottom;
                _menuCache = new Canvas(cacheW, cacheH);
                _menuCache.Clear(Color.Transparent);

                int mx = ShadowPadX;
                int my = ShadowPadTop;

                FillRoundedRectAA(_menuCache, ShadowColor, mx, my + 3, menuWidth, menuHeight, menuRadius);
                FillRoundedRectAA(_menuCache, BackgroundColor, mx, my, menuWidth, menuHeight, menuRadius);
                DrawRoundedOutlineAA(_menuCache, BorderColor, mx, my, menuWidth, menuHeight, menuRadius, 1f);

                int footerY = my + menuHeight - footerHeight;
                _menuCache.DrawLine(SeparatorColor, mx + 16, footerY, mx + menuWidth - 16, footerY);
            }

            int sw = menuWidth - 40;
            if (_searchCache == null || _lastSearchFocused != searchFocused)
            {
                _searchCache ??= new Canvas(sw, searchHeight);
                _searchCache.Clear(Color.Transparent);

                Color sBorder = searchFocused ? ActiveBorderColor : BorderColor;
                FillRoundedRectAA(_searchCache, SearchColor, 0, 0, sw, searchHeight, searchRadius);
                DrawRoundedOutlineAA(_searchCache, sBorder, 0, 0, sw, searchHeight, searchRadius, 1f);
                _lastSearchFocused = searchFocused;
            }

            if (_tileNormalCache == null)
            {
                _tileNormalCache = new Canvas(tileSize, tileSize);
                _tileNormalCache.Clear(Color.Transparent);
                FillRoundedRectAA(_tileNormalCache, TileColor, 0, 0, tileSize, tileSize, tileRadius);
                DrawRoundedOutlineAA(_tileNormalCache, BorderColor, 0, 0, tileSize, tileSize, tileRadius, 1f);

                int iconSize = 44;
                int iconX = (tileSize - iconSize) / 2;
                FillRoundedRectAA(_tileNormalCache, AccentColor, iconX, 12, iconSize, iconSize, iconRadius);
            }

            if (_tileHoverCache == null)
            {
                _tileHoverCache = new Canvas(tileSize, tileSize);
                _tileHoverCache.Clear(Color.Transparent);
                FillRoundedRectAA(_tileHoverCache, HoverColor, 0, 0, tileSize, tileSize, tileRadius);
                DrawRoundedOutlineAA(_tileHoverCache, ActiveBorderColor, 0, 0, tileSize, tileSize, tileRadius, 1f);

                int iconSize = 44;
                int iconX = (tileSize - iconSize) / 2;
                FillRoundedRectAA(_tileHoverCache, AccentColor, iconX, 12, iconSize, iconSize, iconRadius);
            }

            if (_powerNormalCache == null)
            {
                _powerNormalCache = new Canvas(38, 38);
                _powerNormalCache.Clear(Color.Transparent);
                FillRoundedRectAA(_powerNormalCache, TileColor, 0, 0, 38, 38, powerRadius);
                DrawRoundedOutlineAA(_powerNormalCache, BorderColor, 0, 0, 38, 38, powerRadius, 1f);
            }

            if (_powerHoverCache == null)
            {
                _powerHoverCache = new Canvas(38, 38);
                _powerHoverCache.Clear(Color.Transparent);
                FillRoundedRectAA(_powerHoverCache, HoverColor, 0, 0, 38, 38, powerRadius);
                DrawRoundedOutlineAA(_powerHoverCache, ActiveBorderColor, 0, 0, 38, 38, powerRadius, 1f);
            }
        }

        private static bool MatchesSearch(MenuItem item)
        {
            if (selectedCategory > 0 && item.Category != Categories[selectedCategory])
                return false;

            return string.IsNullOrEmpty(searchText) || item.Text.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0;
        }
        private static int GetVisibleItemCount()
        {
            int count = 0;

            for (int i = 0; i < Items.Length; i++)
                if (MatchesSearch(Items[i])) count++;

            return count;
        }

        private static int GetVisibleItemIndex(int visibleIndex)
        {
            int count = 0;

            for (int i = 0; i < Items.Length; i++)
            {
                if (!MatchesSearch(Items[i])) continue;
                if (count == visibleIndex) return i;
                count++;
            }

            return -1;
        }

        private static int GetGridX(int menuX)
        {
            int gridWidth = gridColumns * tileSize + (gridColumns - 1) * tileSpacing;
            return menuX + (menuWidth - gridWidth) / 2;
        }

        private static int GetGridY(int menuY)
        {
            return menuY + 140;
        }

        private static int GetTileX(int menuX, int visibleIndex)
        {
            return GetGridX(menuX) + (visibleIndex % gridColumns) * (tileSize + tileSpacing);
        }

        private static int GetTileY(int menuY, int visibleIndex)
        {
            return GetGridY(menuY) + (visibleIndex / gridColumns) * (tileSize + tileSpacing);
        }

        private static int GetChipWidth(string text, Font font)
        {
            return MeasureText(text, font) + 24;
        }

        private static int GetChipAt(int menuX, int menuY, int mouseX, int mouseY)
        {
            Font font = FontManager.UiFont;
            int cx = menuX + 20;
            int cy = menuY + ChipY;

            for (int i = 0; i < Categories.Length; i++)
            {
                int w = GetChipWidth(Categories[i], font);

                if (mouseX >= cx && mouseX < cx + w && mouseY >= cy && mouseY < cy + ChipHeight)
                    return i;

                cx += w + ChipGap;
            }

            return -1;
        }

        private static void DrawChips(Canvas canvas, int menuX, int menuY, Font font)
        {
            int fontHeight = GetFontHeight(font);
            int cx = menuX + 20;
            int cy = menuY + ChipY;

            for (int i = 0; i < Categories.Length; i++)
            {
                int w = GetChipWidth(Categories[i], font);
                bool selected = i == selectedCategory;
                bool hovered = hoveredIndex == -10 - i;

                Color fill = selected ? AccentColor : hovered ? HoverColor : TileColor;

                FillRoundedRectAA(canvas, fill, cx, cy, w, ChipHeight, ChipHeight / 2f);
                if (!selected)
                    DrawRoundedOutlineAA(canvas, BorderColor, cx, cy, w, ChipHeight, ChipHeight / 2f, 1f);

                DrawText(canvas, Categories[i], font, TextColor, cx + 12, cy + (ChipHeight - fontHeight) / 2);

                cx += w + ChipGap;
            }
        }

        private static void DrawSearch(Canvas canvas, int x, int y, Font font)
        {
            if (_searchCache != null)
                canvas.DrawCanvas(_searchCache, x, y);

            int fontHeight = GetFontHeight(font);
            string displayText = string.IsNullOrEmpty(searchText) ? "Ara..." : searchText;
            Color textColor = string.IsNullOrEmpty(searchText) ? SecondaryTextColor : TextColor;

            DrawText(canvas, displayText, font, textColor, x + 14, y + (searchHeight - fontHeight) / 2);
        }

        private static void DrawTile(Canvas canvas, int x, int y, MenuItem item, bool hovered, Font font)
        {
            Canvas? tileCache = hovered ? _tileHoverCache : _tileNormalCache;
            if (tileCache != null)
                canvas.DrawCanvas(tileCache, x, y);

            int iconSize = 44;
            int iconX = x + (tileSize - iconSize) / 2;
            int iconY = y + 12;

            string iconText = item.Text.Length > 0 ? item.Text.Substring(0, 1).ToUpperInvariant() : "?";
            int iconTextWidth = MeasureText(iconText, font);
            int fontHeight = GetFontHeight(font);

            DrawText(canvas, iconText, font, TextColor, iconX + (iconSize - iconTextWidth) / 2, iconY + (iconSize - fontHeight) / 2);

            int textWidth = MeasureText(item.Text, font);
            string label = item.Text;

            if (textWidth > tileSize - 8)
            {
                while (label.Length > 0 && MeasureText(label + "...", font) > tileSize - 8)
                    label = label.Substring(0, label.Length - 1);

                label += "...";
                textWidth = MeasureText(label, font);
            }

            DrawText(canvas, label, font, TextColor, x + (tileSize - textWidth) / 2, y + 68);
        }

        private static void DrawPowerButton(Canvas canvas, int x, int y, string symbol, bool hovered, Font font)
        {
            Canvas? powerCache = hovered ? _powerHoverCache : _powerNormalCache;
            if (powerCache != null)
                canvas.DrawCanvas(powerCache, x, y);

            int textWidth = MeasureText(symbol, font);
            int fontHeight = GetFontHeight(font);

            DrawText(canvas, symbol, font, TextColor, x + (38 - textWidth) / 2, y + (38 - fontHeight) / 2);
        }

        private static string GetUserName()
        {
            return UserManager.IsLoggedIn && !string.IsNullOrEmpty(UserManager.CurrentUser) ? UserManager.CurrentUser : "Guest";
        }

        private static string GetElevationText()
        {
            if (PermissionManager.IsElevated) return "Elevated";
            if (UserManager.IsRoot) return "Root";
            return "Standard user";
        }

        public static void Draw(Canvas canvas)
        {
            if (canvas == null) return;

            EnsureCaches();

            int x = GetMenuX(canvas);
            int y = GetMenuY(canvas);

            if (_menuCache != null)
                canvas.DrawCanvas(_menuCache, x - ShadowPadX, y - ShadowPadTop);

            Font font = FontManager.UiFont;
            int fontHeight = GetFontHeight(font);

            DrawText(canvas, "Uygulamalar", font, TextColor, x + 20, y + 16);
            DrawSearch(canvas, x + 20, y + 54, font);
            DrawChips(canvas, x, y, font);

            int visibleCount = GetVisibleItemCount();
            int maxVisible = gridColumns * 3;

            for (int i = 0; i < visibleCount && i < maxVisible; i++)
            {
                int itemIndex = GetVisibleItemIndex(i);
                if (itemIndex < 0) continue;

                DrawTile(canvas, GetTileX(x, i), GetTileY(y, i), Items[itemIndex], hoveredIndex == itemIndex, font);
            }

            if (visibleCount == 0)
            {
                string noResults = "Sonuç bulunamadı";
                int textWidth = MeasureText(noResults, font);
                DrawText(canvas, noResults, font, SecondaryTextColor, x + (menuWidth - textWidth) / 2, y + 270);
            }

            int footerY = y + menuHeight - footerHeight;

            string username = GetUserName();
            string elevation = GetElevationText();

            DrawText(canvas, username, font, TextColor, x + 20, footerY + 13);
            DrawText(canvas, elevation, font, SecondaryTextColor, x + 20, footerY + 13 + fontHeight + 2);

            int restartX = x + menuWidth - 100;
            int shutdownX = x + menuWidth - 54;
            int powerY = footerY + 16;

            DrawPowerButton(canvas, restartX, powerY, "↻", hoveredIndex == -2, font);
            DrawPowerButton(canvas, shutdownX, powerY, "⏻", hoveredIndex == -3, font);
        }

        public static bool IsInside(int mouseX, int mouseY)
        {
            if (Init.canvas == null) return false;

            int x = GetMenuX(Init.canvas);
            int y = GetMenuY(Init.canvas);

            return mouseX >= x && mouseX < x + menuWidth && mouseY >= y && mouseY < y + menuHeight;
        }

        public static void UpdateHover(int mouseX, int mouseY)
        {
            if (Init.canvas == null)
            {
                hoveredIndex = -1;
                return;
            }

            int x = GetMenuX(Init.canvas);
            int y = GetMenuY(Init.canvas);

            hoveredIndex = -1;

            int chip = GetChipAt(x, y, mouseX, mouseY);
            if (chip >= 0)
            {
                hoveredIndex = -10 - chip;
                return;
            }

            int visibleCount = GetVisibleItemCount();
            int maxVisible = gridColumns * 3;

            for (int i = 0; i < visibleCount && i < maxVisible; i++)
            {
                int itemIndex = GetVisibleItemIndex(i);
                if (itemIndex < 0) continue;

                int tileX = GetTileX(x, i);
                int tileY = GetTileY(y, i);

                if (mouseX >= tileX && mouseX < tileX + tileSize && mouseY >= tileY && mouseY < tileY + tileSize)
                {
                    hoveredIndex = itemIndex;
                    return;
                }
            }

            int footerY = y + menuHeight - footerHeight;
            int powerY = footerY + 16;

            if (mouseX >= x + menuWidth - 100 && mouseX < x + menuWidth - 62 && mouseY >= powerY && mouseY < powerY + 38)
                hoveredIndex = -2;
            else if (mouseX >= x + menuWidth - 54 && mouseX < x + menuWidth - 16 && mouseY >= powerY && mouseY < powerY + 38)
                hoveredIndex = -3;
        }

        public static void Click(int mouseX, int mouseY)
        {
            if (Init.canvas == null) return;

            int x = GetMenuX(Init.canvas);
            int y = GetMenuY(Init.canvas);

            int clickedChip = GetChipAt(x, y, mouseX, mouseY);
            if (clickedChip >= 0)
            {
                selectedCategory = clickedChip;
                searchFocused = false;
                hoveredIndex = -1;
                return;
            }

            int searchX = x + 20;
            int searchY = y + 54;

            if (mouseX >= searchX && mouseX < searchX + menuWidth - 40 && mouseY >= searchY && mouseY < searchY + searchHeight)
            {
                searchFocused = true;
                return;
            }

            searchFocused = false;

            if (hoveredIndex == -2)
            {
                hoveredIndex = -1;
                Taskbar.MenuOpen = false;
                Reboot();
                return;
            }

            if (hoveredIndex == -3)
            {
                hoveredIndex = -1;
                Taskbar.MenuOpen = false;
                Shutdown();
                return;
            }

            if (hoveredIndex < 0 || hoveredIndex >= Items.Length) return;

            int visibleIndex = -1;

            for (int i = 0; i < GetVisibleItemCount(); i++)
            {
                if (GetVisibleItemIndex(i) == hoveredIndex)
                {
                    visibleIndex = i;
                    break;
                }
            }

            if (visibleIndex < 0) return;

            int tileX = GetTileX(x, visibleIndex);
            int tileY = GetTileY(y, visibleIndex);

            if (mouseX < tileX || mouseX >= tileX + tileSize || mouseY < tileY || mouseY >= tileY + tileSize)
                return;

            Action execute = Items[hoveredIndex].Execute;
            hoveredIndex = -1;
            searchText = "";
            Taskbar.MenuOpen = false;

            execute?.Invoke();
        }

        public static void KeyPressed(KeyEvent keyEvent)
        {
            if (!Taskbar.MenuOpen || !searchFocused) return;

            if (keyEvent.Key == Key.Backspace)
            {
                if (searchText.Length > 0)
                    searchText = searchText.Substring(0, searchText.Length - 1);

                hoveredIndex = -1;
            }
            else if (keyEvent.Key == Key.Enter)
            {
                int visibleCount = GetVisibleItemCount();

                if (visibleCount > 0)
                {
                    int itemIndex = GetVisibleItemIndex(0);
                    if (itemIndex >= 0)
                    {
                        Action execute = Items[itemIndex].Execute;
                        searchText = "";
                        searchFocused = false;
                        hoveredIndex = -1;
                        Taskbar.MenuOpen = false;
                        execute?.Invoke();
                    }
                }
            }
            else if (keyEvent.KeyChar != '\0' && !char.IsControl(keyEvent.KeyChar))
            {
                searchText += keyEvent.KeyChar;
                hoveredIndex = -1;
            }
        }

        public static void ResetSearch()
        {
            searchText = "";
            searchFocused = false;
            hoveredIndex = -1;
            selectedCategory = 0;
        }
    }
}
