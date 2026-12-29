using System.Drawing;
using Cosmos.Kernel.System;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;
using HolmiumOS.System;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI
{
    public static class TaskbarMenu
    {
        public static bool MenuOpen => Taskbar.MenuOpen;

        public static object? ToolTipTarget
        {
            get
            {
                if (!MenuOpen)
                    return null;
                if (hoveredIndex >= 0 && hoveredIndex < Items.Length)
                    return Items[hoveredIndex];

                int buttonIndex = GetFooterButtonIndex(hoveredIndex);
                return buttonIndex >= 0 ? FooterToolTipTargets[buttonIndex] : null;
            }
        }
        public static string? ToolTipText
        {
            get
            {
                if (!MenuOpen)
                    return null;
                if (hoveredIndex >= 0 && hoveredIndex < Items.Length)
                    return $"Aç: {Items[hoveredIndex].Text}";

                int buttonIndex = GetFooterButtonIndex(hoveredIndex);
                return buttonIndex >= 0 ? FooterButtonNames[buttonIndex] : null;
            }
        }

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
        private const int ShadowPadX = 4;
        private const int ShadowPadTop = 2;
        private const int ShadowPadBottom = 6;

        private const float menuRadius = 12f;
        private const float searchRadius = 8f;
        private const float tileRadius = 8f;
        private const float powerRadius = 8f;

        private static int hoveredIndex = -1;
        private static string searchText = "";
        private static bool searchFocused;
        private static readonly string[] Categories = ["Tümü", "Sistem", "Araçlar", "Eğlence"];
        private static int selectedCategory;

        private static float _scrollY;
        private static float _targetScrollY;
        private static float _scrollAnimationStartY;
        private static long _scrollAnimationStartedAt = -1;
        private static int _maxScrollY;
        private static int _contentHeight;
        private static bool _scrollbarHovered;
        private static bool _draggingScrollbar;
        private static int _dragStartMouseY;
        private static float _dragStartScrollY;
        private static readonly int[] _categoryOffsets = new int[4];

        private static bool _lastLeftDown;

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
        private static Canvas? _contentCache;
        private static readonly Canvas?[] _footerNormalCache = new Canvas?[4];
        private static readonly Canvas?[] _footerHoverCache = new Canvas?[4];
        private static readonly object[] FooterToolTipTargets =
        [
            new object(), new object(), new object(), new object()
        ];
        private static readonly string[] FooterButtonNames =
        [
            "Ekranı kilitle", "Oturumu kapat", "Yeniden başlat", "Kapat"
        ];
        private static BitmapIcon? _lockIcon;
        private static BitmapIcon? _logoutIcon;

        private static readonly Canvas?[] _tileNormalCache = new Canvas?[21]; //TODO: Her Yeni APP Eklendiğinde Burayı Güncelle
        private static readonly Canvas?[] _tileHoverCache = new Canvas?[21]; //TODO: Her Yeni APP Eklendiğinde Burayı Güncelle

        private static readonly Canvas?[] _chipNormalCache = new Canvas?[4];
        private static readonly Canvas?[] _chipSelectedCache = new Canvas?[4];
        private static readonly Canvas?[] _chipHoverCache = new Canvas?[4];

        private static string? _lastSearchText;
        private static bool _lastSearchFocused;
        private static int _lastContentScrollY = int.MinValue;
        private static int _lastContentHoveredTile = int.MinValue;
        private static BitmapIcon? _userAvatar;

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

        private static readonly MenuItem[] BaseItems =
        [
            new MenuItem("Ayarlar", "Sistem", () => AppManager.Run<Apps.Settings>()),
            new MenuItem("Hakkında", "Sistem", () => AppManager.Run<Apps.About>()),
            new MenuItem("Dosya Yöneticisi", "Sistem", LaunchFileManager),
            new MenuItem("Görev Yöneticisi", "Sistem", () => AppManager.Run<Apps.TaskManager>()),
            new MenuItem("Günlük Görüntüleyici", "Sistem", () => AppManager.Run<Apps.LogViewer>()),
            new MenuItem("Disk Yöneticisi", "Sistem", () => AppManager.Run<Apps.DiskManager>()),
            new MenuItem("Terminal", "Sistem", () => AppManager.Run<Apps.Terminal>()),
            new MenuItem("Browser", "Sistem", () => AppManager.Run<Apps.Browser>()),
            new MenuItem("Hesap Makinesi", "Araçlar", () => AppManager.Run<Apps.Calculator>()),
            new MenuItem("Not Defteri", "Araçlar", () => AppManager.Run<Apps.Notepad>(null)),
            new MenuItem("Resim Görüntüleyici", "Araçlar", () => AppManager.Run<Apps.ImageViewer>()),
            new MenuItem("Paint", "Araçlar", () => AppManager.Run<Apps.Paint>()),
            new MenuItem("Tablo (Excel)", "Araçlar", () => AppManager.Run<Apps.Spreadsheet>()),
            new MenuItem("Takvim", "Araçlar", () => AppManager.Run<Apps.CalendarApp>()),
            new MenuItem("Saat", "Araçlar", () => AppManager.Run<Apps.Clock>()),
            new MenuItem("Kronometre", "Araçlar", () => AppManager.Run<Apps.Stopwatch>()),
            new MenuItem("Ağ Araçları", "Araçlar", () => AppManager.Run<Apps.NetTools>()),
            new MenuItem("MineClone", "Eğlence", () => AppManager.Run<Apps.MineClone>()),
            new MenuItem("Sayı Tahmin", "Eğlence", () => AppManager.Run<Apps.NumberGuess>()),
            new MenuItem("Kontrol Vitrini", "Eğlence", () => AppManager.Run<Apps.Showcase>()),
        ];

        private static readonly MenuItem[] LiveItems = CreateLiveItems();
        private static MenuItem[] Items => Init.IsLiveMode ? LiveItems : BaseItems;

        private static MenuItem[] CreateLiveItems()
        {
            var items = new MenuItem[BaseItems.Length + 1];
            Array.Copy(BaseItems, items, BaseItems.Length);
            items[BaseItems.Length] = new MenuItem("Kurulum", "Sistem", LaunchInstaller);
            return items;
        }

        private static void LaunchInstaller()
        {
            if (!Init.IsLiveMode)
                return;

            for (int i = 0; i < AppManager.apps.Count; i++)
                if (AppManager.apps[i] is Apps.Installer)
                    return;

            AppManager.Run<Apps.Installer>();
        }

        private static void LaunchFileManager()
        {
            var app = new Apps.FileManager(UserManager.HomeDirectory);
            AppManager.Run(app);
        }

        private static void Reboot() => Power.Reboot();
        private static void Shutdown() => Power.Shutdown();

        private static void LockSession()
        {
            if (!UserManager.IsLoggedIn)
                return;

            Taskbar.MenuOpen = false;
            UserManager.LockSession();
            LockScreen.Activate();
        }

        private static void Logout()
        {
            Taskbar.MenuOpen = false;
            LockScreen.Deactivate();
            WindowManager.CloseAll();
            UserManager.Logout();
            Init.MarkSceneDirty();
        }

        private static int GetMenuX(Canvas canvas) => menuMargin;
        private static int GetMenuY(Canvas canvas) => canvas.Mode.Height - Taskbar.Height - menuHeight - 12;

        private static int MeasureText(string text, Font font)
        {
            return font is TrueTypeFont ttf ? ttf.MeasureString(text ?? "", FontManager.UiFontSize) : font.MeasureString(text ?? "");
        }

        private static int GetFontHeight(Font font)
        {
            return font is TrueTypeFont ttf ? ttf.GetLineHeight(FontManager.UiFontSize) : font.Height;
        }

        private static void DrawText(Canvas canvas, string text, Font font, Color color, int x, int y)
        {
            if (font is TrueTypeFont ttf) canvas.DrawString(text ?? "", ttf, FontManager.UiFontSize, color, x, y);
            else canvas.DrawString(text ?? "", font, color, x, y);
        }

        private static int GetChipWidth(string text, Font font) => MeasureText(text, font) + 24;

        private static void DrawCachedBox(Canvas canvas, int x, int y, int width, int height, Color fill, Color border, float radius)
        {
            ControlVisuals.BoxCached(canvas, x, y, width, height, fill, border, radius);
        }

        private static Canvas CreateBoxCache(int width, int height, Color fill, Color border, float radius)
        {
            Canvas result = new Canvas(width, height);
            result.Clear(Color.Transparent);
            DrawCachedBox(result, 0, 0, width, height, fill, border, radius);
            return result;
        }

        private static void EnsureMenuCache()
        {
            if (_menuCache != null) return;

            int cacheW = menuWidth + ShadowPadX * 2;
            int cacheH = menuHeight + ShadowPadTop + ShadowPadBottom;

            _menuCache = new Canvas(cacheW, cacheH);
            _menuCache.Clear(Color.Transparent);

            int mx = ShadowPadX;
            int my = ShadowPadTop;

            DrawCachedBox(_menuCache, mx, my + 3, menuWidth, menuHeight, ShadowColor, ShadowColor, menuRadius);
            DrawCachedBox(_menuCache, mx, my, menuWidth, menuHeight, BackgroundColor, BorderColor, menuRadius);

            int footerY = my + menuHeight - footerHeight;
            _menuCache.DrawLine(SeparatorColor, mx + 16, footerY, mx + menuWidth - 16, footerY);
        }

        private static void EnsureSearchCache()
        {
            if (_searchCache != null && _lastSearchText == searchText && _lastSearchFocused == searchFocused) return;

            _searchCache = new Canvas(menuWidth - 40, searchHeight);
            _searchCache.Clear(Color.Transparent);

            DrawCachedBox(_searchCache, 0, 0, menuWidth - 40, searchHeight, SearchColor, searchFocused ? ActiveBorderColor : BorderColor, searchRadius);

            Font font = FontManager.UiFont;
            int fontHeight = GetFontHeight(font);
            bool empty = string.IsNullOrEmpty(searchText);
            DrawText(_searchCache, empty ? "Ara..." : searchText, font, empty ? SecondaryTextColor : TextColor, 14, (searchHeight - fontHeight) / 2);

            _lastSearchText = searchText;
            _lastSearchFocused = searchFocused;
        }

        private static void EnsureTileCache(int index)
        {
            if (index < 0 || index >= _tileNormalCache.Length) return;
            if (_tileNormalCache[index] != null && _tileHoverCache[index] != null) return;

            Font font = FontManager.UiFont;
            MenuItem item = Items[index];

            string label = item.Text;
            int maxWidth = tileSize - 8;

            while (label.Length > 0 && MeasureText(label, font) > maxWidth)
                label = label.Substring(0, label.Length - 1);

            if (label != item.Text)
            {
                while (label.Length > 0 && MeasureText(label + "...", font) > maxWidth)
                    label = label.Substring(0, label.Length - 1);

                label += "...";
            }

            int textWidth = MeasureText(label, font);
            const int badgeSize = 44;
            int badgeX = (tileSize - badgeSize) / 2;
            int badgeY = 12;

            _tileNormalCache[index] = CreateBoxCache(tileSize, tileSize, TileColor, BorderColor, tileRadius);
            _tileHoverCache[index] = CreateBoxCache(tileSize, tileSize, HoverColor, ActiveBorderColor, tileRadius);

            Canvas normal = _tileNormalCache[index]!;
            Canvas hover = _tileHoverCache[index]!;

            DrawCachedBox(normal, badgeX, badgeY, badgeSize, badgeSize, AccentColor, ActiveBorderColor, 8f);
            DrawCachedBox(hover, badgeX, badgeY, badgeSize, badgeSize, AccentColor, ActiveBorderColor, 8f);

            string initial = string.IsNullOrEmpty(item.Text) ? "?" : item.Text.Substring(0, 1).ToUpperInvariant();
            int initialWidth = MeasureText(initial, font);
            int fontHeight = GetFontHeight(font);
            int initialX = badgeX + (badgeSize - initialWidth) / 2;
            int initialY = badgeY + (badgeSize - fontHeight) / 2;
            DrawText(normal, initial, font, TextColor, initialX, initialY);
            DrawText(hover, initial, font, TextColor, initialX, initialY);

            int textX = (tileSize - textWidth) / 2;
            DrawText(normal, label, font, TextColor, textX, 68);
            DrawText(hover, label, font, TextColor, textX, 68);
        }

        private static void EnsureFooterButtonCaches()
        {
            for (int i = 0; i < _footerNormalCache.Length; i++)
            {
                if (_footerNormalCache[i] != null && _footerHoverCache[i] != null)
                    continue;

                BitmapIcon icon = GetFooterIcon(i);
                _footerNormalCache[i] = CreateFooterButtonCache(icon, TileColor, BorderColor);
                _footerHoverCache[i] = CreateFooterButtonCache(icon, HoverColor, ActiveBorderColor);
            }
        }

        private static BitmapIcon GetFooterIcon(int index)
        {
            return index switch
            {
                0 => _lockIcon ??= BitmapIcon.Load(Init.ResourcePath("Resources/Icons/lock.png")),
                1 => _logoutIcon ??= BitmapIcon.Load(Init.ResourcePath("Resources/Icons/logout.png")),
                2 => AppIconLibrary.GetIcon("reboot"),
                3 => AppIconLibrary.GetIcon("shutdown"),
                _ => throw new ArgumentOutOfRangeException(nameof(index))
            };
        }

        private static Canvas CreateFooterButtonCache(BitmapIcon icon, Color fill, Color border)
        {
            Canvas cache = CreateBoxCache(38, 38, fill, border, powerRadius);
            icon.Draw(cache, 7, 7, 24);
            return cache;
        }

        private static int GetFooterButtonIndex(int hoverIndex) =>
            hoverIndex <= -2 && hoverIndex >= -5 ? -hoverIndex - 2 : -1;

        private static int GetFooterButtonAt(int menuX, int menuY, int mouseX, int mouseY)
        {
            int footerY = menuY + menuHeight - footerHeight;
            int buttonY = footerY + 16;
            if (mouseY < buttonY || mouseY >= buttonY + 38)
                return -1;

            for (int i = 0; i < _footerNormalCache.Length; i++)
            {
                int buttonX = menuX + menuWidth - 54 - (3 - i) * 46;
                if (mouseX >= buttonX && mouseX < buttonX + 38)
                    return i;
            }

            return -1;
        }

        private static void EnsureChipCache(int index)
        {
            if (index < 0 || index >= Categories.Length) return;
            if (_chipNormalCache[index] != null && _chipSelectedCache[index] != null && _chipHoverCache[index] != null) return;

            Font font = FontManager.UiFont;
            int width = GetChipWidth(Categories[index], font);

            _chipNormalCache[index] = CreateBoxCache(width, ChipHeight, TileColor, BorderColor, ChipHeight / 2f);
            _chipSelectedCache[index] = CreateBoxCache(width, ChipHeight, AccentColor, AccentColor, ChipHeight / 2f);
            _chipHoverCache[index] = CreateBoxCache(width, ChipHeight, HoverColor, BorderColor, ChipHeight / 2f);

            int textWidth = MeasureText(Categories[index], font);
            int fontHeight = GetFontHeight(font);
            int textX = (width - textWidth) / 2;
            int textY = (ChipHeight - fontHeight) / 2;

            DrawText(_chipNormalCache[index]!, Categories[index], font, TextColor, textX, textY);
            DrawText(_chipSelectedCache[index]!, Categories[index], font, TextColor, textX, textY);
            DrawText(_chipHoverCache[index]!, Categories[index], font, TextColor, textX, textY);
        }

        private static void EnsureCaches()
        {
            EnsureMenuCache();
            EnsureSearchCache();
            EnsureFooterButtonCaches();

            for (int i = 0; i < Items.Length; i++)
                EnsureTileCache(i);

            for (int i = 0; i < Categories.Length; i++)
                EnsureChipCache(i);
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

        private static int GetGridY(int menuY) => menuY + 140;

        private static int GetChipAt(int menuX, int menuY, int mouseX, int mouseY)
        {
            Font font = FontManager.UiFont;
            int cx = menuX + 20;
            int cy = menuY + ChipY;

            for (int i = 0; i < Categories.Length; i++)
            {
                int width = GetChipWidth(Categories[i], font);
                if (mouseX >= cx && mouseX < cx + width && mouseY >= cy && mouseY < cy + ChipHeight) return i;
                cx += width + ChipGap;
            }

            return -1;
        }

        private static void DrawChips(Canvas canvas, int menuX, int menuY)
        {
            int cx = menuX + 20;
            int cy = menuY + ChipY;

            for (int i = 0; i < Categories.Length; i++)
            {
                EnsureChipCache(i);

                Canvas? cache = i == selectedCategory ? _chipSelectedCache[i] : hoveredIndex == -10 - i ? _chipHoverCache[i] : _chipNormalCache[i];
                if (cache != null) canvas.DrawCanvas(cache, cx, cy);

                cx += GetChipWidth(Categories[i], FontManager.UiFont) + ChipGap;
            }
        }

        private static void DrawTile(Canvas canvas, int x, int y, int index, bool hovered)
        {
            EnsureTileCache(index);
            Canvas? cache = hovered ? _tileHoverCache[index] : _tileNormalCache[index];
            if (cache != null) canvas.DrawCanvas(cache, x, y);
        }

        private static void DrawFooterButton(Canvas canvas, int x, int y, int index, bool hovered)
        {
            if (index < 0 || index >= _footerNormalCache.Length)
                return;

            Canvas? cache = hovered ? _footerHoverCache[index] : _footerNormalCache[index];
            if (cache != null) canvas.DrawCanvas(cache, x, y);
        }

        private static string GetUserName()
        {
            return UserManager.IsLoggedIn && !string.IsNullOrEmpty(UserManager.CurrentUser) ? UserManager.CurrentUser : "Guest";
        }

        private static string GetElevationText()
        {
            if (UserManager.IsRoot) return "Root (Tam Yetki)";
            if (PermissionManager.IsElevated) return "Yonetici Yetkisi";
            return "Standart Kullanici";
        }

        private static void InvalidateContent()
        {
            _lastContentSearchText = null;
            _lastContentScrollY = int.MinValue;
            _lastContentHoveredTile = int.MinValue;
            Init.MarkSceneDirty();
        }

        private static string? _lastContentSearchText;

        public static void Draw(Canvas canvas)
        {
            if (canvas == null || !MenuOpen) return;

            EnsureCaches();

            int x = GetMenuX(canvas);
            int y = GetMenuY(canvas);

            if (_menuCache != null) canvas.DrawCanvas(_menuCache, x - ShadowPadX, y - ShadowPadTop);

            Font font = FontManager.UiFont;
            int fontHeight = GetFontHeight(font);

            DrawText(canvas, "Uygulamalar", font, TextColor, x + 20, y + 16);
            if (_searchCache != null) canvas.DrawCanvas(_searchCache, x + 20, y + 54);

            DrawChips(canvas, x, y);

            int viewTop = y + 138;
            int viewBottom = y + menuHeight - footerHeight - 8;
            int viewHeight = viewBottom - viewTop;

            if (viewHeight > 0)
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
                Canvas content = _contentCache!;
                content.Clear(Color.Transparent);

                int curY = 0;
                bool anyDrawn = false;

                for (int c = 1; c < Categories.Length; c++)
                {
                    string category = Categories[c];
                    _categoryOffsets[c] = curY;

                    int count = 0;
                    for (int i = 0; i < Items.Length; i++)
                        if (Items[i].Category == category && MatchesSearch(Items[i])) count++;

                    if (count == 0) continue;

                    anyDrawn = true;

                    int headerY = curY - renderedScrollY;
                    if (headerY + fontHeight > 0 && headerY < viewHeight)
                        DrawText(content, category, font, SecondaryTextColor, 2, headerY);

                    curY += fontHeight + 8;

                    int col = 0;

                    for (int i = 0; i < Items.Length; i++)
                    {
                        if (Items[i].Category != category || !MatchesSearch(Items[i])) continue;

                        int localX = col * (tileSize + tileSpacing);
                        int localY = curY - renderedScrollY;

                        if (localY + tileSize > 0 && localY < viewHeight)
                            DrawTile(content, localX, localY, i, hoveredIndex == i);

                        col++;
                        if (col >= gridColumns)
                        {
                            col = 0;
                            curY += tileSize + tileSpacing;
                        }
                    }

                    if (col > 0) curY += tileSize + tileSpacing;
                    curY += 10;
                }

                _contentHeight = curY;
                _maxScrollY = Math.Max(0, curY - viewHeight);

                if (_targetScrollY > _maxScrollY) _targetScrollY = _maxScrollY;
                if (_scrollY > _maxScrollY) _scrollY = _maxScrollY;

                if (!anyDrawn)
                {
                    string message = "Sonuç bulunamadı";
                    int textWidth = MeasureText(message, font);
                    DrawText(content, message, font, SecondaryTextColor, (menuWidth - 40 - textWidth) / 2, viewHeight / 2);
                }

                _lastContentSearchText = searchText;
                _lastContentScrollY = renderedScrollY;
                _lastContentHoveredTile = hoveredTile;
            }

            if (_contentCache != null) canvas.DrawCanvas(_contentCache, x + 20, viewTop);

            if (_maxScrollY > 0)
            {
                int sbW = _scrollbarHovered || _draggingScrollbar ? 8 : 4;
                int sbX = x + menuWidth - 6 - sbW;
                int sbH = Math.Max(28, (int)((float)viewHeight * viewHeight / Math.Max(1, _contentHeight)));
                int sbMaxScroll = Math.Max(1, _maxScrollY);
                int sbY = viewTop + (int)(Math.Min(_scrollY, sbMaxScroll) / sbMaxScroll * (viewHeight - sbH));

                Color sbColor = _draggingScrollbar ? ActiveBorderColor : _scrollbarHovered ? Color.FromArgb(160, 160, 178) : Color.FromArgb(95, 95, 108);
                canvas.DrawFilledRectangle(sbColor, sbX, sbY, sbW, sbH);
            }

            int footerY = y + menuHeight - footerHeight;

            _userAvatar ??= BitmapIcon.Load(Init.ResourcePath("Resources/Icons/user-avatar.png"));
            _userAvatar.Draw(canvas, x + 20, footerY + 14, 40);
            DrawText(canvas, GetUserName(), font, TextColor, x + 68, footerY + 13);
            DrawText(canvas, GetElevationText(), font, SecondaryTextColor, x + 68, footerY + 13 + fontHeight + 2);

            int powerY = footerY + 16;

            for (int i = 0; i < _footerNormalCache.Length; i++)
            {
                int buttonX = x + menuWidth - 54 - (3 - i) * 46;
                DrawFooterButton(canvas, buttonX, powerY, i, hoveredIndex == -2 - i);
            }
        }

        public static void UpdateAnimation()
        {
            if (!MenuOpen)
            {
                if (_scrollAnimationStartedAt >= 0) _scrollY = _targetScrollY;
                _scrollAnimationStartedAt = -1;
                return;
            }

            if (_scrollAnimationStartedAt < 0) return;

            float progress = Math.Clamp((AnimationTiming.NowMs - _scrollAnimationStartedAt) / (float)AnimationTiming.TransitionDurationMs, 0f, 1f);
            float eased = AnimationTiming.Ease(progress);
            float next = _scrollAnimationStartY + (_targetScrollY - _scrollAnimationStartY) * eased;

            if (Math.Abs(next - _scrollY) > 0.2f)
            {
                _scrollY = next;
                Init.MarkSceneDirty();
            }

            if (progress >= 1f)
            {
                _scrollY = _targetScrollY;
                _scrollAnimationStartedAt = -1;
                Init.MarkSceneDirty();
            }
        }

        private static void AnimateScrollTo(float target)
        {
            target = Math.Clamp(target, 0f, Math.Max(0f, _maxScrollY));
            if (Math.Abs(target - _targetScrollY) <= 0.2f) return;

            _scrollAnimationStartY = _scrollY;
            _targetScrollY = target;
            _scrollAnimationStartedAt = AnimationTiming.NowMs;
            Init.MarkSceneDirty();
        }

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

            int mx = MouseManager.X;
            int my = MouseManager.Y;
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
                    AnimateScrollTo(Math.Clamp(_targetScrollY + delta * 44f, 0f, _maxScrollY));
                    MouseManager.ResetScrollDelta();
                }
            }

            bool overScrollbar = _maxScrollY > 0 && mx >= x + menuWidth - 24 && mx <= x + menuWidth - 2 && my >= viewTop && my <= viewBottom;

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
                    Init.MarkSceneDirty();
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
            else if (_draggingScrollbar)
            {
                _draggingScrollbar = false;
                Init.MarkSceneDirty();
            }

            _lastLeftDown = leftDown;
        }

        private static int GetTileAt(int mouseX, int mouseY, int x, int y)
        {
            int viewTop = y + 138;
            int viewBottom = y + menuHeight - footerHeight - 8;
            if (mouseY < viewTop || mouseY >= viewBottom) return -1;

            Font font = FontManager.UiFont;
            int fontHeight = GetFontHeight(font);
            int curY = 0;

            for (int c = 1; c < Categories.Length; c++)
            {
                string category = Categories[c];
                int count = 0;

                for (int i = 0; i < Items.Length; i++)
                    if (Items[i].Category == category && MatchesSearch(Items[i])) count++;

                if (count == 0) continue;

                curY += fontHeight + 8;
                int col = 0;

                for (int i = 0; i < Items.Length; i++)
                {
                    if (Items[i].Category != category || !MatchesSearch(Items[i])) continue;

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

                if (col > 0) curY += tileSize + tileSpacing;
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
            if (!MenuOpen || Init.canvas == null)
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
                hoveredIndex = -10 - chip;
            else
            {
                int tile = GetTileAt(mouseX, mouseY, x, y);

                if (tile >= 0) hoveredIndex = tile;
                else
                {
                    int footerButton = GetFooterButtonAt(x, y, mouseX, mouseY);
                    if (footerButton >= 0)
                        hoveredIndex = -2 - footerButton;
                }
            }

            if (hoveredIndex != oldHover)
                Init.MarkSceneDirty();
        }

        public static void Click(int mouseX, int mouseY)
        {
            if (Init.canvas == null || !MenuOpen) return;

            int x = GetMenuX(Init.canvas);
            int y = GetMenuY(Init.canvas);

            int clickedChip = GetChipAt(x, y, mouseX, mouseY);

            if (clickedChip >= 0)
            {
                selectedCategory = clickedChip;

                if (clickedChip == 0) AnimateScrollTo(0f);
                else AnimateScrollTo(Math.Min(_maxScrollY, _categoryOffsets[clickedChip]));

                searchFocused = false;
                hoveredIndex = -1;
                EnsureSearchCache();
                Init.MarkSceneDirty();
                return;
            }

            int searchX = x + 20;
            int searchY = y + 54;

            if (mouseX >= searchX && mouseX < searchX + menuWidth - 40 && mouseY >= searchY && mouseY < searchY + searchHeight)
            {
                if (!searchFocused)
                {
                    searchFocused = true;
                    EnsureSearchCache();
                    Init.MarkSceneDirty();
                }
                return;
            }

            if (searchFocused)
            {
                searchFocused = false;
                EnsureSearchCache();
                Init.MarkSceneDirty();
            }

            int footerButton = GetFooterButtonAt(x, y, mouseX, mouseY);
            if (footerButton >= 0)
            {
                hoveredIndex = -1;
                Taskbar.MenuOpen = false;
                Init.MarkSceneDirty();
                switch (footerButton)
                {
                    case 0:
                        LockSession();
                        break;
                    case 1:
                        Logout();
                        break;
                    case 2:
                        Reboot();
                        break;
                    case 3:
                        Shutdown();
                        break;
                }
                return;
            }

            int tileHit = GetTileAt(mouseX, mouseY, x, y);

            if (tileHit >= 0 && tileHit < Items.Length)
            {
                Action execute = Items[tileHit].Execute;
                hoveredIndex = -1;
                searchText = "";
                searchFocused = false;
                Taskbar.MenuOpen = false;
                ResetSearch();
                Init.MarkSceneDirty();
                execute?.Invoke();
            }
        }

        public static void KeyPressed(KeyEvent keyEvent)
        {
            if (!MenuOpen || !searchFocused) return;

            bool changed = false;

            if (keyEvent.Key == Key.Backspace)
            {
                if (searchText.Length > 0)
                {
                    searchText = searchText.Substring(0, searchText.Length - 1);
                    changed = true;
                }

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
                        ResetSearch();
                        Taskbar.MenuOpen = false;
                        Init.MarkSceneDirty();
                        execute?.Invoke();
                    }
                }

                return;
            }
            else if (keyEvent.KeyChar != '\0' && !char.IsControl(keyEvent.KeyChar))
            {
                searchText += keyEvent.KeyChar;
                hoveredIndex = -1;
                changed = true;
            }

            if (changed)
            {
                EnsureSearchCache();
                InvalidateContent();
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
            _lastLeftDown = false;

            _lastSearchText = null;
            _lastContentSearchText = null;
            _lastContentScrollY = int.MinValue;
            _lastContentHoveredTile = int.MinValue;

            Init.MarkSceneDirty();
        }
    }
}