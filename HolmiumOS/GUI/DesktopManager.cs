using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Apps;
using HolmiumOS.Shell;

namespace HolmiumOS.GUI
{
    public static class DesktopManager
    {
        private class DesktopIcon
        {
            public string Path { get; set; } = "";
            public string Name { get; set; } = "";
            public bool IsDirectory { get; set; }
            public int X { get; set; }
            public int Y { get; set; }
            public int Width { get; set; } = 100;
            public int Height { get; set; } = 100;
            public bool Selected { get; set; }
            public bool Hovered { get; set; }
        }

        private class DesktopMenuItem
        {
            public string Text { get; set; } = "";
            public int Y { get; set; }
            public int Height { get; set; } = 36;
        }

        private static bool subscribed = false;
        private static bool iconRefreshPending = false;

        private static readonly List<DesktopIcon> icons = new List<DesktopIcon>();
        private static readonly List<DesktopMenuItem> contextMenu = new List<DesktopMenuItem>();

        private static bool wasLeftPressed = false;
        private static bool wasRightPressed = false;
        private static string lastUser = "";

        private static DesktopIcon? selectedIcon = null;
        private static DesktopIcon? lastClickedIcon = null;
        private static DesktopIcon? contextIcon = null;

        private static long lastClickTime = 0;
        private static bool contextMenuVisible = false;
        private static int contextMenuX;
        private static int contextMenuY;
        private static int hoveredMenuItem = -1;
        private static DesktopIcon? hoveredIcon = null;

        private static bool isSelecting = false;
        private static int selectionStartX;
        private static int selectionStartY;
        private static int selectionEndX;
        private static int selectionEndY;

        private const int IconStartX = 30;
        private const int IconStartY = 30;
        private static int IconSpacingX => Init.canvas != null ? Math.Clamp((int)Init.canvas.Width / 12, 92, 128) : 110;
        private static int IconSpacingY => Init.canvas != null ? Math.Clamp(((int)Init.canvas.Height - Taskbar.Height) / 7, 96, 128) : 115;
        private const int MaxColumns = 12;
        private const int DoubleClickMilliseconds = 450;
        private const int IconWidth = 100;
        private const int IconHeight = 100;
        private const int ContextMenuItemHeight = 36;
        private const int ContextMenuPadding = 14;

        private const float IconSelectRadius = 8f;
        private const float MenuRadius = 10f;
        private const float MenuHoverRadius = 6f;

        private const int MenuShadowPadX = 4;
        private const int MenuShadowPadTop = 2;
        private const int MenuShadowPadBottom = 6;

        private static readonly Color DesktopTextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color DesktopTextShadow = Color.FromArgb(140, 0, 0, 0);

        private static readonly Color MenuBackground = Color.FromArgb(35, 35, 39);
        private static readonly Color MenuBorder = Color.FromArgb(85, 85, 94);
        private static readonly Color MenuText = Color.FromArgb(246, 245, 244);
        private static readonly Color MenuHover = Color.FromArgb(58, 58, 65);
        private static readonly Color MenuShadow = Color.FromArgb(100, 0, 0, 0);

        private static readonly Color SelectionBoxFill = Color.FromArgb(55, 53, 132, 228);
        private static readonly Color SelectionBoxBorder = Color.FromArgb(96, 205, 255);
        private static readonly Color IconSelectionFill = Color.FromArgb(65, 53, 132, 228);
        private static readonly Color IconSelectionBorder = Color.FromArgb(96, 205, 255);
        private static readonly Color IconHoverFill = Color.FromArgb(65, 59, 130, 246);

        private static readonly Color FolderColor = Color.FromArgb(245, 196, 81);
        private static readonly Color FolderLightColor = Color.FromArgb(255, 218, 125);
        private static readonly Color FolderDarkColor = Color.FromArgb(175, 125, 42);
        private static readonly Color FileColor = Color.FromArgb(238, 240, 244);
        private static readonly Color FileBorderColor = Color.FromArgb(120, 125, 135);
        private static readonly Color FileLineColor = Color.FromArgb(155, 162, 175);

        private static Canvas? _folderCache;
        private static Canvas? _fileCache;
        private static Canvas? _iconSelectCache;
        private static Canvas? _menuCache;
        private static int _lastMenuWidth = -1;
        private static int _lastMenuHeight = -1;

        private static Canvas? _selectionCache;
        private static int _lastSelectionW = -1;
        private static int _lastSelectionH = -1;

        private static void OnFileSystemChanged()
        {
            iconRefreshPending = true;
        }

        private static int CompareNames(string a, string b)
        {
            int length = a.Length < b.Length ? a.Length : b.Length;

            for (int i = 0; i < length; i++)
            {
                char ca = a[i];
                char cb = b[i];

                if (ca >= 'A' && ca <= 'Z')
                    ca = (char)(ca + 32);

                if (cb >= 'A' && cb <= 'Z')
                    cb = (char)(cb + 32);

                if (ca < cb)
                    return -1;

                if (ca > cb)
                    return 1;
            }

            if (a.Length < b.Length)
                return -1;

            if (a.Length > b.Length)
                return 1;

            return 0;
        }

        private static int MeasureText(Font font, string text)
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

        private static void EnsureIconCaches()
        {
            if (_iconSelectCache == null)
            {
                _iconSelectCache = new Canvas(IconWidth, IconHeight);
                _iconSelectCache.Clear(Color.Transparent);
                FillRoundedRectAA(_iconSelectCache, IconSelectionFill, 0, 0, IconWidth, IconHeight, IconSelectRadius);
                DrawRoundedOutlineAA(_iconSelectCache, IconSelectionBorder, 0, 0, IconWidth, IconHeight, IconSelectRadius, 1f);
            }

            if (_folderCache == null)
            {
                _folderCache = new Canvas(48, 42);
                _folderCache.Clear(Color.Transparent);
                FillRoundedRectAA(_folderCache, Color.FromArgb(65, 0, 0, 0), 3, 11, 43, 29, 5f);
                FillRoundedRectAA(_folderCache, FolderDarkColor, 2, 8, 44, 30, 5f);
                FillRoundedRectAA(_folderCache, FolderLightColor, 4, 2, 19, 12, 4f);
                FillRoundedRectAA(_folderCache, FolderColor, 0, 8, 44, 28, 5f);
                FillRoundedRectAA(_folderCache, FolderLightColor, 2, 10, 40, 4, 2f);
                DrawRoundedOutlineAA(_folderCache, FolderDarkColor, 0, 8, 44, 28, 5f, 1f);
            }

            if (_fileCache == null)
            {
                _fileCache = new Canvas(44, 44);
                _fileCache.Clear(Color.Transparent);
                FillRoundedRectAA(_fileCache, Color.FromArgb(65, 0, 0, 0), 8, 3, 34, 39, 4f);
                FillRoundedRectAA(_fileCache, FileColor, 5, 0, 34, 39, 4f);
                DrawRoundedOutlineAA(_fileCache, FileBorderColor, 5, 0, 34, 39, 4f, 1f);

                _fileCache.DrawLine(FileLineColor, 12, 13, 32, 13);
                _fileCache.DrawLine(FileLineColor, 12, 19, 32, 19);
                _fileCache.DrawLine(FileLineColor, 12, 25, 29, 25);
            }
        }

        private static void RebuildMenuCache(int width, int height)
        {
            int cacheW = width + MenuShadowPadX * 2;
            int cacheH = height + MenuShadowPadTop + MenuShadowPadBottom;

            if (_menuCache == null || _lastMenuWidth != width || _lastMenuHeight != height)
                _menuCache = new Canvas(cacheW, cacheH);

            _menuCache.Clear(Color.Transparent);

            int mx = MenuShadowPadX;
            int my = MenuShadowPadTop;

            FillRoundedRectAA(_menuCache, MenuShadow, mx, my + 3, width, height, MenuRadius);
            FillRoundedRectAA(_menuCache, MenuBackground, mx, my, width, height, MenuRadius);
            DrawRoundedOutlineAA(_menuCache, MenuBorder, mx, my, width, height, MenuRadius, 1f);

            _lastMenuWidth = width;
            _lastMenuHeight = height;
        }

        public static void RefreshIcons()
        {
            icons.Clear();
            selectedIcon = null;
            lastClickedIcon = null;
            contextIcon = null;
            contextMenuVisible = false;
            hoveredMenuItem = -1;
            isSelecting = false;

            if (!UserManager.IsLoggedIn)
                return;

            string homeDir = UserManager.HomeDirectory;

            if (string.IsNullOrEmpty(homeDir) || !FileSystemManager.DirectoryExists(homeDir))
                return;

            var entryList = new List<(string Path, string Name, bool IsDirectory)>();

            try
            {
                string[] dirs = FileSystemManager.GetDirectories(homeDir);

                foreach (string dir in dirs)
                {
                    if (string.IsNullOrEmpty(dir))
                        continue;

                    string dirName = Path.GetFileName(dir.TrimEnd('/', '\\'));

                    if (string.IsNullOrEmpty(dirName))
                        continue;

                    string fullPath = homeDir.TrimEnd('/', '\\') + "/" + dirName;
                    fullPath = FileSystemManager.ResolvePath(fullPath);
                    entryList.Add((fullPath, dirName, true));
                }

                string[] files = FileSystemManager.GetFiles(homeDir);

                foreach (string file in files)
                {
                    if (string.IsNullOrEmpty(file))
                        continue;

                    string fileName = Path.GetFileName(file.TrimEnd('/', '\\'));

                    if (string.IsNullOrEmpty(fileName))
                        continue;

                    string fullPath = homeDir.TrimEnd('/', '\\') + "/" + fileName;
                    fullPath = FileSystemManager.ResolvePath(fullPath);
                    entryList.Add((fullPath, fileName, false));
                }

                for (int i = 0; i < entryList.Count - 1; i++)
                {
                    for (int j = i + 1; j < entryList.Count; j++)
                    {
                        if (CompareNames(entryList[i].Name, entryList[j].Name) > 0)
                        {
                            var temp = entryList[i];
                            entryList[i] = entryList[j];
                            entryList[j] = temp;
                        }
                    }
                }

                int col = 0;
                int row = 0;

                foreach (var entry in entryList)
                {
                    icons.Add(new DesktopIcon
                    {
                        Path = entry.Path,
                        Name = entry.Name,
                        IsDirectory = entry.IsDirectory,
                        X = IconStartX + col * IconSpacingX,
                        Y = IconStartY + row * IconSpacingY,
                        Width = IconWidth,
                        Height = IconHeight,
                        Selected = false
                    });

                    col++;

                    if (col >= MaxColumns)
                    {
                        col = 0;
                        row++;
                    }
                }
            }
            catch
            {
            }
        }

        private static void OpenIcon(DesktopIcon? icon)
        {
            if (icon == null)
                return;

            if (icon.IsDirectory)
                AppManager.Run(new FileManager(icon.Path));
            else if (!string.IsNullOrEmpty(icon.Path) && icon.Path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                AppManager.Run(new ImageViewer(icon.Path));
            else
                AppManager.Run(new Notepad(icon.Path));
        }

        public static void Draw(Canvas canvas)
        {
            if (!UserManager.IsLoggedIn || canvas == null)
                return;

            if (!subscribed)
            {
                subscribed = true;
                FileSystemManager.Subscribe(OnFileSystemChanged);
            }

            FileSystemManager.Dispatch();

            if (lastUser != UserManager.CurrentUser)
            {
                lastUser = UserManager.CurrentUser;
                iconRefreshPending = false;
                RefreshIcons();
            }

            if (iconRefreshPending && !isSelecting && !contextMenuVisible)
            {
                iconRefreshPending = false;
            }

            EnsureIconCaches();
            ArrangeIcons((int)canvas.Mode.Width, (int)canvas.Mode.Height);

            if (isSelecting)
                DrawSelectionBox(canvas);

            foreach (DesktopIcon icon in icons)
                DrawIcon(canvas, icon);

            if (contextMenuVisible)
                DrawContextMenu(canvas);
        }

        private static void DrawIcon(Canvas canvas, DesktopIcon icon)
        {
            if (icon.Selected && _iconSelectCache != null)
                canvas.DrawCanvas(_iconSelectCache, icon.X, icon.Y);
            else if (icon.Hovered)
                Controls.ControlVisuals.BoxCached(canvas, icon.X, icon.Y, icon.Width, icon.Height, IconHoverFill, Color.FromArgb(140, 96, 165, 250), 8f);

            int iconX = icon.X + 28;
            int iconY = icon.Y + 5;

            if (icon.IsDirectory)
            {
                if (_folderCache != null)
                    canvas.DrawCanvas(_folderCache, iconX, iconY);
            }
            else
            {
                if (_fileCache != null)
                    canvas.DrawCanvas(_fileCache, iconX, iconY);
            }

            Font font = FontManager.UiFont;
            string displayName = icon.Name ?? "";
            int maxTextWidth = icon.Width - 8;

            if (MeasureText(font, displayName) > maxTextWidth)
            {
                while (displayName.Length > 2 && MeasureText(font, displayName + "..") > maxTextWidth)
                    displayName = displayName.Substring(0, displayName.Length - 1);

                displayName += "..";
            }

            int textWidth = MeasureText(font, displayName);
            int textX = icon.X + (icon.Width - textWidth) / 2;
            int textY = icon.Y + 52;

            DrawText(canvas, displayName, font, DesktopTextShadow, textX + 1, textY + 1);
            DrawText(canvas, displayName, font, DesktopTextColor, textX, textY);
        }

        private static void DrawSelectionBox(Canvas canvas)
        {
            int x = Math.Min(selectionStartX, selectionEndX);
            int y = Math.Min(selectionStartY, selectionEndY);
            int width = Math.Abs(selectionEndX - selectionStartX);
            int height = Math.Abs(selectionEndY - selectionStartY);

            if (width <= 0 || height <= 0)
                return;

            float r = Math.Min(6f, Math.Min(width, height) / 2f);

            if (_selectionCache == null || _lastSelectionW != width || _lastSelectionH != height)
            {
                _selectionCache = new Canvas(width, height);
                _selectionCache.Clear(Color.Transparent);
                FillRoundedRectAA(_selectionCache, SelectionBoxFill, 0, 0, width, height, r);
                DrawRoundedOutlineAA(_selectionCache, SelectionBoxBorder, 0, 0, width, height, r, 1f);
                _lastSelectionW = width;
                _lastSelectionH = height;
            }

            canvas.DrawCanvas(_selectionCache, x, y);
        }

        public static void UpdateMouse(Canvas canvas)
        {
            if (Taskbar.MenuOpen)
            {
                isSelecting = false;
                return;
            }

            if ((int)MouseManager.Y >= canvas.Height - Taskbar.Height)
            {
                isSelecting = false;
                wasLeftPressed = MouseManager.LeftButton;
                wasRightPressed = MouseManager.RightButton;
                return;
            }
            if (!UserManager.IsLoggedIn)
                return;

            int mouseX = (int)MouseManager.X;
            int mouseY = (int)MouseManager.Y;
            bool leftPressed = MouseManager.LeftButton;
            bool rightPressed = MouseManager.RightButton;

            DesktopIcon? nextHover = GetIconAt(mouseX, mouseY);
            if (nextHover != hoveredIcon)
            {
                if (hoveredIcon != null) hoveredIcon.Hovered = false;
                hoveredIcon = nextHover;
                if (hoveredIcon != null) hoveredIcon.Hovered = true;
                Init.MarkSceneDirty();
            }

            foreach (var window in WindowManager.GetWindows())
            {
                if (window != null && window.Contains(mouseX, mouseY))
                {
                    wasLeftPressed = leftPressed;
                    wasRightPressed = rightPressed;
                    return;
                }
            }

            if (contextMenuVisible)
            {
                hoveredMenuItem = GetContextMenuItemAt(mouseX, mouseY);

                if (leftPressed && !wasLeftPressed)
                    HandleContextMenuClick(canvas, mouseX, mouseY);

                wasLeftPressed = leftPressed;
                wasRightPressed = rightPressed;
                return;
            }

            if (rightPressed && !wasRightPressed)
            {
                DesktopIcon? clickedIcon = GetIconAt(mouseX, mouseY);
                contextIcon = clickedIcon;

                if (clickedIcon != null)
                {
                    SelectIcon(clickedIcon);
                    WindowManager.ClearFocus();
                }
                else
                {
                    ClearSelection();
                    WindowManager.ClearFocus();
                }

                ShowContextMenu(canvas, mouseX, mouseY);
                wasRightPressed = rightPressed;
                return;
            }

            if (leftPressed && !wasLeftPressed)
            {
                DesktopIcon? icon = GetIconAt(mouseX, mouseY);

                if (icon != null)
                {
                    SelectIcon(icon);
                    WindowManager.ClearFocus();
                }
                else
                {
                    isSelecting = true;
                    selectionStartX = mouseX;
                    selectionStartY = mouseY;
                    selectionEndX = mouseX;
                    selectionEndY = mouseY;
                    ClearSelection();
                    WindowManager.ClearFocus();
                }
            }

            if (leftPressed && isSelecting)
            {
                selectionEndX = mouseX;
                selectionEndY = mouseY;
                UpdateBoxSelection();
            }

            if (!leftPressed && wasLeftPressed)
            {
                if (isSelecting)
                {
                    selectionEndX = mouseX;
                    selectionEndY = mouseY;
                    UpdateBoxSelection();
                    isSelecting = false;
                }
                else
                {
                    DesktopIcon? icon = GetIconAt(mouseX, mouseY);

                    if (icon != null)
                        HandleIconClick(icon);
                }
            }

            wasLeftPressed = leftPressed;
            wasRightPressed = rightPressed;
        }

        private static void HandleIconClick(DesktopIcon icon)
        {
            long now = DateTime.Now.Ticks / TimeSpan.TicksPerMillisecond;
            bool doubleClick = lastClickedIcon == icon && now - lastClickTime <= DoubleClickMilliseconds;

            if (doubleClick)
            {
                lastClickedIcon = null;
                lastClickTime = 0;
                OpenIcon(icon);
            }
            else
            {
                SelectIcon(icon);
                lastClickedIcon = icon;
                lastClickTime = now;
            }
        }

        private static DesktopIcon? GetIconAt(int x, int y)
        {
            for (int i = icons.Count - 1; i >= 0; i--)
            {
                DesktopIcon icon = icons[i];

                if (x >= icon.X && x <= icon.X + icon.Width && y >= icon.Y && y <= icon.Y + icon.Height)
                    return icon;
            }

            return null;
        }

        private static void UpdateBoxSelection()
        {
            int left = Math.Min(selectionStartX, selectionEndX);
            int right = Math.Max(selectionStartX, selectionEndX);
            int top = Math.Min(selectionStartY, selectionEndY);
            int bottom = Math.Max(selectionStartY, selectionEndY);

            foreach (DesktopIcon icon in icons)
            {
                int iconLeft = icon.X;
                int iconRight = icon.X + icon.Width;
                int iconTop = icon.Y;
                int iconBottom = icon.Y + icon.Height;

                icon.Selected = iconRight >= left && iconLeft <= right && iconBottom >= top && iconTop <= bottom;
            }

            selectedIcon = null;

            foreach (DesktopIcon icon in icons)
            {
                if (icon.Selected)
                {
                    selectedIcon = icon;
                    break;
                }
            }
        }

        private static void SelectIcon(DesktopIcon? icon)
        {
            foreach (DesktopIcon item in icons)
                item.Selected = false;

            if (icon != null)
            {
                icon.Selected = true;
                selectedIcon = icon;
            }
            else
            {
                selectedIcon = null;
            }
        }

        private static void ClearSelection()
        {
            foreach (DesktopIcon icon in icons)
                icon.Selected = false;

            selectedIcon = null;
        }

        private static int GetContextMenuWidth()
        {
            Font font = FontManager.UiFont;
            int maxWidth = 0;

            foreach (DesktopMenuItem item in contextMenu)
            {
                int textWidth = MeasureText(font, item.Text);

                if (textWidth > maxWidth)
                    maxWidth = textWidth;
            }

            return maxWidth + ContextMenuPadding * 2;
        }

        private static void ShowContextMenu(Canvas canvas, int x, int y)
        {
            contextMenu.Clear();
            hoveredMenuItem = -1;

            if (contextIcon != null)
            {
                contextMenu.Add(new DesktopMenuItem { Text = "Aç", Y = 0 });
                contextMenu.Add(new DesktopMenuItem { Text = "Sil", Y = ContextMenuItemHeight });
                contextMenu.Add(new DesktopMenuItem { Text = "Yenile", Y = ContextMenuItemHeight * 2 });
            }
            else
            {
                contextMenu.Add(new DesktopMenuItem { Text = "Yeni Klasör", Y = 0 });
                contextMenu.Add(new DesktopMenuItem { Text = "Yeni Dosya", Y = ContextMenuItemHeight });
                contextMenu.Add(new DesktopMenuItem { Text = "Arka Planı Değiştir", Y = ContextMenuItemHeight * 2 });
                contextMenu.Add(new DesktopMenuItem { Text = "Yenile", Y = ContextMenuItemHeight * 3 });
            }

            contextMenuX = x;
            contextMenuY = y;

            int screenWidth = (int)canvas.Mode.Width;
            int screenHeight = (int)canvas.Mode.Height;
            int menuWidth = GetContextMenuWidth();
            int menuHeight = contextMenu.Count * ContextMenuItemHeight;

            if (contextMenuX + menuWidth > screenWidth)
                contextMenuX = screenWidth - menuWidth;

            if (contextMenuY + menuHeight > screenHeight)
                contextMenuY = screenHeight - menuHeight;

            if (contextMenuX < 0)
                contextMenuX = 0;

            if (contextMenuY < 0)
                contextMenuY = 0;

            contextMenuVisible = true;
        }

        private static void DrawContextMenu(Canvas canvas)
        {
            int width = GetContextMenuWidth();
            int itemHeight = ContextMenuItemHeight;
            int height = contextMenu.Count * itemHeight;

            if (width <= 0 || height <= 0)
                return;

            RebuildMenuCache(width, height);

            if (_menuCache != null)
                canvas.DrawCanvas(_menuCache, contextMenuX - MenuShadowPadX, contextMenuY - MenuShadowPadTop);

            Font font = FontManager.UiFont;
            int fontHeight = GetFontHeight(font);

            for (int i = 0; i < contextMenu.Count; i++)
            {
                DesktopMenuItem item = contextMenu[i];
                int itemY = contextMenuY + item.Y;
                int textX = contextMenuX + ContextMenuPadding;
                int textY = itemY + (itemHeight - fontHeight) / 2;

                if (i == hoveredMenuItem && width > 8 && itemHeight > 4)
                    FillRoundedRectAA(canvas, MenuHover, contextMenuX + 4, itemY + 2, width - 8, itemHeight - 4, MenuHoverRadius);

                DrawText(canvas, item.Text, font, MenuText, textX, textY);
            }
        }

        private static int GetContextMenuItemAt(int x, int y)
        {
            int width = GetContextMenuWidth();
            int height = contextMenu.Count * ContextMenuItemHeight;

            if (x < contextMenuX || x >= contextMenuX + width || y < contextMenuY || y >= contextMenuY + height)
                return -1;

            int index = (y - contextMenuY) / ContextMenuItemHeight;

            if (index < 0 || index >= contextMenu.Count)
                return -1;

            return index;
        }

        private static void HandleContextMenuClick(Canvas canvas, int x, int y)
        {
            int width = GetContextMenuWidth();
            int height = contextMenu.Count * ContextMenuItemHeight;

            if (x < contextMenuX || x >= contextMenuX + width || y < contextMenuY || y >= contextMenuY + height)
            {
                contextMenuVisible = false;
                contextIcon = null;
                hoveredMenuItem = -1;
                return;
            }

            int index = (y - contextMenuY) / ContextMenuItemHeight;

            if (index < 0 || index >= contextMenu.Count)
                return;

            string action = contextMenu[index].Text;
            contextMenuVisible = false;
            hoveredMenuItem = -1;

            if (action == "Aç")
            {
                if (contextIcon != null)
                    OpenIcon(contextIcon);
            }
            else if (action == "Sil")
            {
                if (contextIcon != null)
                {
                    try
                    {
                        if (contextIcon.IsDirectory)
                        {
                            if (FileSystemManager.DirectoryExists(contextIcon.Path))
                                FileSystemManager.DeleteDirectory(contextIcon.Path, true);
                        }
                        else
                        {
                            if (FileSystemManager.FileExists(contextIcon.Path))
                                FileSystemManager.DeleteFile(contextIcon.Path);
                        }
                        RefreshIcons();
                        Init.MarkSceneDirty();
                    }
                    catch
                    {
                    }
                }
            }
            else if (action == "Yeni Klasör")
            {
                string defaultPath = UserManager.IsLoggedIn ? UserManager.HomeDirectory : "/home";

                var msg = new MessageBox("Yeni Klasör", "Klasör adı girin:", true, "YeniKlasor", (inputName) =>
                {
                    if (!string.IsNullOrEmpty(inputName))
                    {
                        try
                        {
                            string targetPath = defaultPath.TrimEnd('/', '\\') + "/" + inputName.Trim();
                            targetPath = FileSystemManager.ResolvePath(targetPath);
                            FileSystemManager.CreateDirectory(targetPath);
                        }
                        catch
                        {
                        }
                    }
                });

                AppManager.Run(msg);
            }
            else if (action == "Yeni Dosya")
            {
                string defaultPath = UserManager.IsLoggedIn ? UserManager.HomeDirectory : "/home";

                var msg = new MessageBox("Yeni Dosya", "Dosya adı girin (örn: not.txt):", true, "yeni.txt", (inputName) =>
                {
                    if (!string.IsNullOrEmpty(inputName))
                    {
                        try
                        {
                            string targetPath = defaultPath.TrimEnd('/', '\\') + "/" + inputName.Trim();
                            targetPath = FileSystemManager.ResolvePath(targetPath);
                            FileSystemManager.CreateFile(targetPath);
                        }
                        catch
                        {
                        }
                    }
                });

                AppManager.Run(msg);
            }
            else if (action == "Yenile")
            {
                RefreshIcons();
            }
            else if (action == "Arka Planı Değiştir")
            {
                AppManager.Run(new DesktopBackground());
            }

            contextIcon = null;
        }

        private static void ArrangeIcons(int screenWidth, int screenHeight)
        {
            int usableWidth = Math.Max(IconWidth, screenWidth - IconStartX * 2);
            int columns = Math.Min(MaxColumns, Math.Max(1, usableWidth / IconWidth));
            int spacingX = columns > 1 ? Math.Max(IconWidth, (usableWidth - IconWidth) / (columns - 1)) : IconWidth;
            int spacingY = Math.Max(IconHeight + 12, Math.Min(132, (Math.Max(IconHeight, screenHeight - Taskbar.Height - IconStartY - 24)) / Math.Max(1, (icons.Count + columns - 1) / columns)));
            for (int i = 0; i < icons.Count; i++)
            {
                icons[i].X = IconStartX + (i % columns) * spacingX;
                icons[i].Y = IconStartY + (i / columns) * spacingY;
            }
        }
    }
}
