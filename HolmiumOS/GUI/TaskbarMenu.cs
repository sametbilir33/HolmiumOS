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
        public static bool MenuOpen => Taskbar.MenuOpen;
        public static object? ToolTipTarget =>
            MenuOpen && hoveredIndex >= 0 && hoveredIndex < Items.Length ? Items[hoveredIndex] : null;
        public static string? ToolTipText =>
            MenuOpen && hoveredIndex >= 0 && hoveredIndex < Items.Length
                ? $"Aç: {Items[hoveredIndex].Text}"
                : null;

        private const int menuWidth = 480;
        private const int menuHeight = 620;
        private const int ChipY = 102;
        private const int ChipHeight = 26;
        private const int ChipGap = 6;
        private const int menuMargin = 12;

        private const int tileSize = 100;
        private const int tileSpacing = 8;
        private const int gridColumns = 4;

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

        private static float _scrollY = 0f;
        private static float _targetScrollY = 0f;
        private static float _scrollAnimationStartY;
        private static long _scrollAnimationStartedAt = -1;
        private static int _maxScrollY = 0;
        private static int _contentHeight = 0;
        private static bool _scrollbarHovered = false;
        private static bool _draggingScrollbar = false;
        private static int _dragStartMouseY = 0;
        private static float _dragStartScrollY = 0f;
        private static readonly int[] _categoryOffsets = new int[4];

        public static void UpdateAnimation()
        {
            if (!MenuOpen)
            {
                if (_scrollAnimationStartedAt >= 0)
                    _scrollY = _targetScrollY;
                _scrollAnimationStartedAt = -1;
                return;
            }

            if (_scrollAnimationStartedAt < 0)
                return;

            float progress = Math.Clamp(
                (AnimationTiming.NowMs - _scrollAnimationStartedAt) /
                (float)AnimationTiming.TransitionDurationMs,
                0f,
                1f);
            float eased = AnimationTiming.Ease(progress);
            float nextScrollY = _scrollAnimationStartY +
                (_targetScrollY - _scrollAnimationStartY) * eased;

            if (Math.Abs(nextScrollY - _scrollY) > 0.2f)
            {
                _scrollY = nextScrollY;
                Init.MarkSceneDirty();
            }

            if (progress >= 1f)
            {
                _scrollY = _targetScrollY;
                _scrollAnimationStartedAt = -1;
                Init.MarkSceneDirty();
            }
        }

        private static void AnimateScrollTo(float targetScrollY)
        {
            targetScrollY = Math.Clamp(targetScrollY, 0f, Math.Max(0f, _maxScrollY));
            if (Math.Abs(targetScrollY - _targetScrollY) <= 0.2f)
                return;

            _scrollAnimationStartY = _scrollY;
            _targetScrollY = targetScrollY;
            _scrollAnimationStartedAt = AnimationTiming.NowMs;
            Init.MarkSceneDirty();
        }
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
        private static Canvas? _contentCache;
        private static Canvas? _searchCache;
        private static bool _lastSearchFocused;
        private static string? _lastContentSearchText;
        private static int _lastContentScrollY = int.MinValue;
        private static int _lastContentHoveredTile = int.MinValue;

        private static Canvas? _tileNormalCache;
        private static Canvas? _tileHoverCache;

        private static Canvas? _powerNormalCache;
        private static Canvas? _powerHoverCache;

        private class MenuItem
        {
            public string Text;
            public string Category;
            public string IconKey;
            public Action Execute;

            public MenuItem(string text, string category, string iconKey, Action execute)
            {
                Text = text;
                Category = category;
                IconKey = iconKey;
                Execute = execute;
            }
        }

        private static readonly MenuItem[] Items =
        {
            new MenuItem("Ayarlar", "Sistem", "settings", () => AppManager.Run<Apps.Settings>(90, 70)),
            new MenuItem("Hakkında", "Sistem", "about", () => AppManager.Run<Apps.About>(70, 70)),
            new MenuItem("Dosya Yöneticisi", "Sistem", "filemanager", LaunchFileManager),
            new MenuItem("Görev Yöneticisi", "Sistem", "taskmanager", () => AppManager.Run<Apps.TaskManager>(80, 60)),
            new MenuItem("Hesap Makinesi", "Araçlar", "calculator", () => AppManager.Run<Apps.Calculator>(50, 50)),
            new MenuItem("Not Defteri", "Araçlar", "notepad", LaunchNotepad),
            new MenuItem("Resim Görüntüleyici", "Araçlar", "imageviewer", () => AppManager.Run<Apps.ImageViewer>(100, 80)),
            new MenuItem("Tablo (Excel)", "Araçlar", "spreadsheet", () => AppManager.Run<Apps.Spreadsheet>(80, 70)),
            new MenuItem("Takvim", "Araçlar", "calendar", () => AppManager.Run<Apps.CalendarApp>(100, 80)),
            new MenuItem("Saat", "Araçlar", "clock", () => AppManager.Run<Apps.Clock>(100, 80)),
            new MenuItem("Kronometre", "Araçlar", "stopwatch", () => AppManager.Run<Apps.Stopwatch>(120, 100)),
            new MenuItem("Sayı Tahmin", "Eğlence", "numberguess", () => AppManager.Run<Apps.NumberGuess>(140, 120)),
            new MenuItem("Kontrol Vitrini", "Eğlence", "showcase", () => AppManager.Run<Apps.Showcase>(70, 70))
        };

        private static void LaunchFileManager()
        {
            var app = new Apps.FileManager(UserManager.HomeDirectory);
            AppManager.Run(app);
        }

        private static void LaunchNotepad()
        {
            var app = new Apps.Notepad(null);
            AppManager.Run(app);
        }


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

            AppIconLibrary.GetIcon(item.IconKey).Draw(canvas, iconX, iconY, iconSize);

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

        private static void DrawPowerButton(Canvas canvas, int x, int y, string iconKey, bool hovered)
        {
            Canvas? powerCache = hovered ? _powerHoverCache : _powerNormalCache;
            if (powerCache != null)
                canvas.DrawCanvas(powerCache, x, y);

            const int iconSize = 24;
            AppIconLibrary.GetIcon(iconKey).Draw(
                canvas,
                x + (38 - iconSize) / 2,
                y + (38 - iconSize) / 2,
                iconSize);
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

            int viewTop = y + 138;
            int viewBottom = y + menuHeight - footerHeight - 8;
            int viewHeight = viewBottom - viewTop;

            if (viewHeight > 0 && menuWidth > 40)
            {
                if (_contentCache == null || _contentCache.Mode.Width != menuWidth - 40 || _contentCache.Mode.Height != viewHeight)
                {
                    _contentCache = new Canvas(menuWidth - 40, viewHeight);
                    _lastContentSearchText = null;
                }
            }

            int renderedScrollY = (int)_scrollY;
            int hoveredTile = hoveredIndex >= 0 ? hoveredIndex : -1;
            bool rebuildContent = _contentCache != null &&
                                  (!string.Equals(_lastContentSearchText, searchText, StringComparison.Ordinal) ||
                                   _lastContentScrollY != renderedScrollY ||
                                   _lastContentHoveredTile != hoveredTile);
            if (rebuildContent)
            {
                Canvas contentCache = _contentCache!;
                contentCache.Clear(Color.Transparent);

                int curY = 0;
                bool anyDrawn = false;
                _categoryOffsets[0] = 0;

                for (int c = 1; c < Categories.Length; c++)
                {
                    string cat = Categories[c];
                    _categoryOffsets[c] = curY;

                    int catCount = 0;
                    for (int i = 0; i < Items.Length; i++)
                    {
                        if (Items[i].Category == cat && MatchesSearch(Items[i]))
                            catCount++;
                    }

                    if (catCount == 0)
                        continue;

                    anyDrawn = true;
                    int headerLocalY = curY - renderedScrollY;
                    if (headerLocalY + fontHeight > 0 && headerLocalY < viewHeight)
                        DrawText(contentCache, cat, font, SecondaryTextColor, 2, headerLocalY);

                    curY += fontHeight + 8;

                    int col = 0;
                    for (int i = 0; i < Items.Length; i++)
                    {
                        if (Items[i].Category != cat || !MatchesSearch(Items[i]))
                            continue;

                        int localX = col * (tileSize + tileSpacing);
                        int localY = curY - renderedScrollY;

                        if (localY + tileSize > 0 && localY < viewHeight)
                            DrawTile(contentCache, localX, localY, Items[i], hoveredIndex == i, font);

                        col++;
                        if (col >= gridColumns)
                        {
                            col = 0;
                            curY += tileSize + tileSpacing;
                        }
                    }

                    if (col > 0)
                        curY += tileSize + tileSpacing;

                    curY += 10;
                }

                _contentHeight = curY;
                _maxScrollY = Math.Max(0, curY - viewHeight);
                if (_targetScrollY > _maxScrollY) _targetScrollY = _maxScrollY;
                if (_scrollY > _maxScrollY) _scrollY = _maxScrollY;

                if (!anyDrawn)
                {
                    string noResults = "Sonuç bulunamadı";
                    int textWidth = MeasureText(noResults, font);
                    DrawText(contentCache, noResults, font, SecondaryTextColor, (menuWidth - 40 - textWidth) / 2, viewHeight / 2);
                }

                _lastContentSearchText = searchText;
                _lastContentScrollY = renderedScrollY;
                _lastContentHoveredTile = hoveredTile;
            }

            if (_contentCache != null)
                canvas.DrawCanvas(_contentCache, x + 20, viewTop);

            if (_maxScrollY > 0)
            {
                int sbW = (_scrollbarHovered || _draggingScrollbar) ? 8 : 4;
                int sbX = x + menuWidth - 6 - sbW;
                int sbH = Math.Max(28, (int)((float)viewHeight * viewHeight / Math.Max(1, _contentHeight)));
                int sbMaxScroll = _maxScrollY > 0 ? _maxScrollY : 1;
                int sbY = viewTop + (int)((Math.Min(_scrollY, sbMaxScroll) / sbMaxScroll) * (viewHeight - sbH));
                Color sbColor = _draggingScrollbar
                    ? Color.FromArgb(96, 205, 255)
                    : _scrollbarHovered
                        ? Color.FromArgb(160, 160, 178)
                        : Color.FromArgb(95, 95, 108);
                FillRoundedRectAA(canvas, sbColor, sbX, sbY, sbW, sbH, sbW / 2f);
            }

            int footerY = y + menuHeight - footerHeight;

            string username = GetUserName();
            string elevation = GetElevationText();

            DrawText(canvas, username, font, TextColor, x + 20, footerY + 13);
            DrawText(canvas, elevation, font, SecondaryTextColor, x + 20, footerY + 13 + fontHeight + 2);

            int restartX = x + menuWidth - 100;
            int shutdownX = x + menuWidth - 54;
            int powerY = footerY + 16;

            DrawPowerButton(canvas, restartX, powerY, "reboot", hoveredIndex == -2);
            DrawPowerButton(canvas, shutdownX, powerY, "shutdown", hoveredIndex == -3);
        }

        private static bool _lastLeftDown = false;

        public static void UpdateScrollAndMouse()
        {
            if (!MenuOpen || Init.canvas == null)
            {
                _draggingScrollbar = false;
                _scrollbarHovered = false;
                _lastLeftDown = false;
                return;
            }

            int x = GetMenuX(Init.canvas);
            int y = GetMenuY(Init.canvas);
            int viewTop = y + 138;
            int viewBottom = y + menuHeight - footerHeight - 8;
            int viewHeight = viewBottom - viewTop;

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool leftDown = MouseManager.LeftButton;
            bool leftClick = leftDown && !_lastLeftDown;

            if (WindowManager.ContainsOpenContextMenu(mx, my))
            {
                _draggingScrollbar = false;
                _scrollbarHovered = false;
                _lastLeftDown = leftDown;
                return;
            }

            if (IsInside(mx, my))
            {
                int delta = MouseManager.ScrollDelta;
                if (delta != 0)
                {
                    float maxScroll = _maxScrollY > 0 ? _maxScrollY : 0f;
                    AnimateScrollTo(Math.Clamp(_targetScrollY + delta * 44f, 0f, maxScroll));
                    MouseManager.ResetScrollDelta();
                    Init.MarkSceneDirty();
                }
            }

            bool overScrollbar = _maxScrollY > 0 &&
                                 mx >= x + menuWidth - 24 && mx <= x + menuWidth - 2 &&
                                 my >= viewTop && my <= viewBottom;

            if (overScrollbar != _scrollbarHovered)
            {
                _scrollbarHovered = overScrollbar;
                Init.MarkSceneDirty();
            }

            if (leftDown)
            {
                if (leftClick && overScrollbar && !_draggingScrollbar)
                {
                    _draggingScrollbar = true;
                    _scrollAnimationStartedAt = -1;
                    _dragStartMouseY = my;
                    _dragStartScrollY = _scrollY;
                }

                if (_draggingScrollbar && _maxScrollY > 0)
                {
                    int sbH = Math.Max(28, (int)((float)viewHeight * viewHeight / Math.Max(1, _contentHeight)));
                    int track = Math.Max(1, viewHeight - sbH);
                    float ratio = (float)_maxScrollY / track;
                    float next = Math.Clamp(_dragStartScrollY + (my - _dragStartMouseY) * ratio, 0f, _maxScrollY);
                    if (Math.Abs(next - _scrollY) > 0.2f)
                    {
                        _scrollY = next;
                        _targetScrollY = next;
                        _scrollAnimationStartedAt = -1;
                        Init.MarkSceneDirty();
                    }
                }
            }
            else
            {
                _draggingScrollbar = false;
            }

            _lastLeftDown = leftDown;
        }

        private static int GetTileAt(int mouseX, int mouseY, int x, int y)
        {
            int viewTop = y + 138;
            int viewBottom = y + menuHeight - footerHeight - 8;
            if (mouseY < viewTop || mouseY >= viewBottom)
                return -1;

            Font font = FontManager.UiFont;
            int fontHeight = GetFontHeight(font);
            int curY = 0;

            for (int c = 1; c < Categories.Length; c++)
            {
                string cat = Categories[c];
                int catCount = 0;
                for (int i = 0; i < Items.Length; i++)
                {
                    if (Items[i].Category == cat && MatchesSearch(Items[i]))
                        catCount++;
                }

                if (catCount == 0) continue;
                curY += fontHeight + 8;

                int col = 0;
                for (int i = 0; i < Items.Length; i++)
                {
                    if (Items[i].Category != cat || !MatchesSearch(Items[i]))
                        continue;

                    int tileX = x + 20 + col * (tileSize + tileSpacing);
                    int tileY = viewTop + curY - (int)_scrollY;

                    if (mouseX >= tileX && mouseX < tileX + tileSize && mouseY >= tileY && mouseY < tileY + tileSize)
                        return i;

                    col++;
                    if (col >= gridColumns)
                    {
                        col = 0;
                        curY += tileSize + tileSpacing;
                    }
                }

                if (col > 0)
                    curY += tileSize + tileSpacing;

                curY += 10;
            }

            return -1;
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

            int oldHover = hoveredIndex;
            hoveredIndex = -1;

            int chip = GetChipAt(x, y, mouseX, mouseY);
            if (chip >= 0)
            {
                hoveredIndex = -10 - chip;
                if (hoveredIndex != oldHover) Init.MarkSceneDirty();
                return;
            }

            int tileHit = GetTileAt(mouseX, mouseY, x, y);
            if (tileHit >= 0)
            {
                hoveredIndex = tileHit;
                if (hoveredIndex != oldHover) Init.MarkSceneDirty();
                return;
            }

            int footerY = y + menuHeight - footerHeight;
            int powerY = footerY + 16;

            if (mouseX >= x + menuWidth - 100 && mouseX < x + menuWidth - 62 && mouseY >= powerY && mouseY < powerY + 38)
                hoveredIndex = -2;
            else if (mouseX >= x + menuWidth - 54 && mouseX < x + menuWidth - 16 && mouseY >= powerY && mouseY < powerY + 38)
                hoveredIndex = -3;

            if (hoveredIndex != oldHover) Init.MarkSceneDirty();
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
                if (clickedChip == 0)
                    AnimateScrollTo(0f);
                else
                    AnimateScrollTo(Math.Min(_maxScrollY, _categoryOffsets[clickedChip]));
                searchFocused = false;
                hoveredIndex = -1;
                Init.MarkSceneDirty();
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

            int tileHit = GetTileAt(mouseX, mouseY, x, y);
            if (tileHit >= 0 && tileHit < Items.Length)
            {
                Action execute = Items[tileHit].Execute;
                hoveredIndex = -1;
                searchText = "";
                Taskbar.MenuOpen = false;
                execute?.Invoke();
            }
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
            _scrollY = 0f;
            _targetScrollY = 0f;
            _scrollAnimationStartY = 0f;
            _scrollAnimationStartedAt = -1;
            _draggingScrollbar = false;
            _scrollbarHovered = false;
        }
    }
}
