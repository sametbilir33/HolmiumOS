using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI
{
    public class Window
    {
        private enum SnapTarget
        {
            None,
            LeftHalf,
            RightHalf,
            TopLeft,
            TopRight,
            BottomLeft,
            BottomRight,
            TopHalf,
            BottomHalf,
            LeftThird,
            RightThird,
            Maximize
        }

        private enum ResizeCorner
        {
            None,
            TopLeft,
            TopRight,
            BottomLeft,
            BottomRight,
            Left,
            Right,
            Top,
            Bottom
        }

        public AppBase App { get; set; }
        public string Title { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; private set; }
        public int Height { get; private set; }

        public bool IsMaximized { get; private set; } = false;
        public bool IsSnapped { get; private set; } = false;
        public bool Resizing { get; private set; } = false;

        private ResizeCorner _resizeCorner = ResizeCorner.None;
        private int _resizeStartMouseX;
        private int _resizeStartMouseY;
        private int _resizeStartX;
        private int _resizeStartY;
        private int _resizeStartW;
        private int _resizeStartH;

        private int _minWidth;
        private int _minHeight;

        private int _restoreX;
        private int _restoreY;
        private int _restoreWidth;
        private int _restoreHeight;
        private bool _hasRestoreBounds = false;

        private SnapTarget _activeSnap = SnapTarget.None;
        private Rectangle _snapPreviewRect = Rectangle.Empty;

        private ContextMenu? _systemMenu;
        private long _lastIconClickAt = -1;
        public bool SystemMenuOpen => _systemMenu?.IsOpen == true;

        private bool _active;
        public bool Active
        {
            get => _active;
            set
            {
                if (_active != value)
                {
                    _active = value;
                    if (!value)
                    {
                        Menu?.Close();
                        ContextMenu?.Close();
                        _systemMenu?.Close();
                    }
                    _cacheDirty = true;
                }
            }
        }

        public bool Dragging { get; set; }
        public bool IsMinimized { get; set; } = false;

        public List<Control> Controls { get; set; } = new List<Control>();

        public const int TitleBarHeight = 44;
        private const int AboveTaskbarGap = 8;
        private static int TaskbarReserveHeight => Taskbar.Height + AboveTaskbarGap;
        private const int ResizeCornerSize = 16;
        private const int ResizeEdgeSize = 6;

        private const int PaddingX = 20;
        private const int PaddingY = 25;

        private const int ButtonSize = 26;
        private const int ButtonGap = 6;
        private const int ButtonTop = 8;

        private const float WinRadius = 8f;
        private const float ButtonRadius = 6f;
        private const int ShadowPadX = 10;
        private const int ShadowPadTop = 6;
        private const int ShadowPadBottom = 12;

        private int dragX, dragY;
        private int dragOffsetX, dragOffsetY;

        private Canvas? _frameCache;
        private bool _cacheDirty = true;

        private static readonly Color WindowColor = Color.FromArgb(35, 35, 39);
        private static readonly Color TitleBarColor = Color.FromArgb(44, 44, 49);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color ActiveBorderColor = Color.FromArgb(96, 205, 255);
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color MutedTextColor = Color.FromArgb(175, 175, 182);
        private static readonly Color ButtonColor = Color.FromArgb(52, 52, 58);
        private static readonly Color SeparatorColor = Color.FromArgb(68, 68, 76);
        private static readonly Color InactiveTitleBarColor = Color.FromArgb(38, 38, 42);
        private static readonly Color InactiveTextColor = Color.FromArgb(128, 128, 136);
        private static readonly Color InactiveBorderColor = Color.FromArgb(62, 62, 70);

        private static readonly Color ButtonHoverColor = Color.FromArgb(70, 70, 78);
        private static readonly Color ButtonPressedColor = Color.FromArgb(42, 42, 46);
        private static readonly Color CloseHoverColor = Color.FromArgb(196, 43, 28);
        private static readonly Color ClosePressedColor = Color.FromArgb(160, 32, 20);

        private enum CaptionButton { None, Minimize, Maximize, Close }
        private CaptionButton _hoverButton = CaptionButton.None;
        private bool _hoverPressed;
        public MenuBar? Menu { get; private set; }
        public int ContentTop => (Menu != null && Menu.Visible) ? Menu.Height + 1 : 0;
        public int ClientWidth => Math.Max(1, Width - PaddingX);
        public int ClientHeight => Math.Max(1, Height - TitleBarHeight - ContentTop - PaddingY);
        public int MinimumWidth { get; set; }
        public int MinimumHeight { get; set; }
        public Action<int, int>? SizeChanged;
        private bool _lastMenuHot;
        private long _animStart = AnimationTiming.NowMs;
        private bool _closing;
        public bool IsClosing => _closing;
        public bool CloseFinished { get; private set; }
        public ContextMenu? ContextMenu { get; private set; }
        public void BeginClose()
        {
            if (_closing) return;

            _closing = true;
            _animStart = AnimationTiming.NowMs;
            Menu?.Close();
            ContextMenu?.Close();
            _systemMenu?.Close();
            Init.MarkSceneDirty();
        }

        public void BeginOpen()
        {
            _closing = false;
            CloseFinished = false;
            _animStart = AnimationTiming.NowMs;
            Init.MarkSceneDirty();
        }
        public void SetMenuBar(MenuBar menu)
        {
            Menu = menu;
            UpdateSize();
            _cacheDirty = true;
            Init.MarkSceneDirty();
        }

        private void SyncMenu()
        {
            if (Menu == null) return;
            Menu.X = X + 1;
            Menu.Y = Y + TitleBarHeight + 1;
            Menu.Width = Math.Max(1, Width - 2);
        }

        public Window(AppBase app, string title, int x, int y)
        {
            App = app;
            Title = title ?? "Uygulama";
            X = x;
            Y = y;

            Font font = FontManager.UiFont;
            int titleWidth = MeasureText(Title, font);
            int minWidth = titleWidth + 154;

            Width = minWidth;
            Height = TitleBarHeight + 60;
            _minWidth = Width;
            _minHeight = Height;
            _cacheDirty = true;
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

        private static Color BlendAlpha(Color src, float coverage)
        {
            float clamped = Math.Clamp(coverage, 0f, 1f);
            int alpha = (int)(src.A * clamped);
            if (alpha <= 0) return Color.FromArgb(0, src.R, src.G, src.B);
            return Color.FromArgb(alpha, src.R, src.G, src.B);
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
                    float coverage = Math.Clamp(radius - dist + 0.5f, 0f, 1f);

                    Color pt = BlendAlpha(color, coverage);
                    if (pt.A > 0)
                        canvas.DrawPoint(pt, px, py);
                }
            }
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

                    float outerCov = Math.Clamp(outerR - dist + 0.5f, 0f, 1f);
                    float innerCov = innerR > 0f ? Math.Clamp(dist - innerR + 0.5f, 0f, 1f) : 1f;
                    float cov = Math.Min(outerCov, innerCov);

                    Color pt = BlendAlpha(color, cov);
                    if (pt.A > 0)
                        canvas.DrawPoint(pt, px, py);
                }
            }
        }

        private static void FillTopRoundedRectAA(Canvas canvas, Color color, int x, int y, int width, int height, float radius)
        {
            if (canvas == null || width <= 0 || height <= 0) return;

            radius = Math.Max(0f, Math.Min(radius, Math.Min(width, height)));
            if (radius <= 0.5f)
            {
                canvas.DrawFilledRectangle(color, x, y, width, height);
                return;
            }

            int rCeil = (int)Math.Ceiling(radius);

            if (width - rCeil * 2 > 0)
                canvas.DrawFilledRectangle(color, x + rCeil, y, width - rCeil * 2, height);

            if (height - rCeil > 0)
            {
                canvas.DrawFilledRectangle(color, x, y + rCeil, rCeil, height - rCeil);
                canvas.DrawFilledRectangle(color, x + width - rCeil, y + rCeil, rCeil, height - rCeil);
            }

            DrawCornerFillAA(canvas, color, x + radius, y + radius, radius, -1, -1);
            DrawCornerFillAA(canvas, color, x + width - radius, y + radius, radius, 1, -1);
        }

        private int GetCloseButtonX(int winLeft) => winLeft + Width - ButtonSize - 7;
        private int GetMaxButtonX(int winLeft) => GetCloseButtonX(winLeft) - ButtonSize - ButtonGap;
        private int GetMinButtonX(int winLeft) => GetMaxButtonX(winLeft) - ButtonSize - ButtonGap;

        private Color GetCaptionFill(CaptionButton b)
        {
            if (_hoverButton != b) return ButtonColor;

            if (b == CaptionButton.Close)
                return _hoverPressed ? ClosePressedColor : CloseHoverColor;

            return _hoverPressed ? ButtonPressedColor : ButtonHoverColor;
        }

        private Color GetCaptionIcon(CaptionButton b)
        {
            if (_hoverButton == b)
                return b == CaptionButton.Close ? Color.White : TextColor;

            return Active ? MutedTextColor : InactiveTextColor;
        }

        public void UpdateCaptionHover(int mx, int my, bool pressed)
        {
            CaptionButton h = CaptionButton.None;

            if (!IsMinimized && !Dragging && !Resizing)
            {
                if (CloseContains(mx, my)) h = CaptionButton.Close;
                else if (MaximizeContains(mx, my)) h = CaptionButton.Maximize;
                else if (MinimizeContains(mx, my)) h = CaptionButton.Minimize;
            }

            bool p = h != CaptionButton.None && pressed;

            if (h != _hoverButton || p != _hoverPressed)
            {
                _hoverButton = h;
                _hoverPressed = p;
                _cacheDirty = true;
                Init.MarkSceneDirty();
            }
        }

        private void RebuildCache()
        {
            int cacheW = Width + ShadowPadX * 2;
            int cacheH = Height + ShadowPadTop + ShadowPadBottom;

            if (_frameCache == null || _frameCache.Width != cacheW || _frameCache.Height != cacheH)
                _frameCache = new Canvas((int)cacheW, (int)cacheH);

            _frameCache.Clear(Color.Transparent);

            int winX = ShadowPadX;
            int winY = ShadowPadTop;
            float radius = IsMaximized ? 0f : WinRadius;

            const int shadowLayers = 6;
            const int shadowOffsetY = 3;
            float maxAlpha = Active ? 14f : 7f;

            // gölge: maksimizede döngü çalışmaz
            {
                for (int i = IsMaximized ? 0 : shadowLayers; i >= 1; i--)
                {
                    float t = 1f - (float)(i - 1) / shadowLayers;
                    int layerAlpha = Math.Max(1, (int)(maxAlpha * t * t));
                    FillRoundedRectAA(
                                _frameCache,
                                Color.FromArgb(layerAlpha, 0, 0, 0),
                                winX - i,
                                winY + shadowOffsetY - i,
                                Width + i * 2,
                                Height + i * 2,
                                WinRadius + i * 0.85f);
                }

                FillRoundedRectAA(_frameCache, WindowColor, winX, winY, Width, Height, radius);

                int titleH = Math.Min(TitleBarHeight, Height);
                float titleRadius = IsMaximized ? 0f : Math.Max(1f, WinRadius - 1f);
                FillTopRoundedRectAA(_frameCache, Active ? TitleBarColor : InactiveTitleBarColor, winX + 1, winY + 1, Width - 2, titleH - 1, titleRadius);

                if (Height > TitleBarHeight)
                    _frameCache.DrawLine(SeparatorColor, winX + 1, winY + TitleBarHeight, winX + Width - 2, winY + TitleBarHeight);

                Font font = FontManager.UiFont;
                int fontHeight = GetFontHeight(font);
                int titleTextY = winY + (TitleBarHeight - fontHeight) / 2;
                App.Icon.Draw(_frameCache, winX + 10, winY + 10, 24);
                DrawText(_frameCache, Title ?? "", font, Active ? TextColor : InactiveTextColor, winX + 42, titleTextY);

                int closeX = GetCloseButtonX(winX);
                int maxX = GetMaxButtonX(winX);
                int minX = GetMinButtonX(winX);
                int buttonY = winY + ButtonTop;

                Color btnBorder = Active ? BorderColor : InactiveBorderColor;

                Color minFill = GetCaptionFill(CaptionButton.Minimize);
                Color minIcon = GetCaptionIcon(CaptionButton.Minimize);
                Color maxFill = GetCaptionFill(CaptionButton.Maximize);
                Color maxIcon = GetCaptionIcon(CaptionButton.Maximize);
                Color closeFill = GetCaptionFill(CaptionButton.Close);
                Color closeIcon = GetCaptionIcon(CaptionButton.Close);

                FillRoundedRectAA(_frameCache, minFill, minX, buttonY, ButtonSize, ButtonSize, ButtonRadius);
                DrawRoundedOutlineAA(_frameCache, btnBorder, minX, buttonY, ButtonSize, ButtonSize, ButtonRadius, 1f);
                _frameCache.DrawLine(minIcon, minX + 7, buttonY + 17, minX + ButtonSize - 7, buttonY + 17);
                _frameCache.DrawLine(minIcon, minX + 7, buttonY + 18, minX + ButtonSize - 7, buttonY + 18);

                FillRoundedRectAA(_frameCache, maxFill, maxX, buttonY, ButtonSize, ButtonSize, ButtonRadius);
                DrawRoundedOutlineAA(_frameCache, btnBorder, maxX, buttonY, ButtonSize, ButtonSize, ButtonRadius, 1f);

                if (!IsMaximized)
                {
                    DrawRoundedOutlineAA(_frameCache, maxIcon, maxX + 7, buttonY + 7, ButtonSize - 14, ButtonSize - 14, 1.5f, 1f);
                }
                else
                {
                    DrawRoundedOutlineAA(_frameCache, maxIcon, maxX + 10, buttonY + 7, ButtonSize - 16, ButtonSize - 16, 1.5f, 1f);
                    FillRoundedRectAA(_frameCache, maxFill, maxX + 6, buttonY + 11, ButtonSize - 16, ButtonSize - 16, 1.5f);
                    DrawRoundedOutlineAA(_frameCache, maxIcon, maxX + 6, buttonY + 11, ButtonSize - 16, ButtonSize - 16, 1.5f, 1f);
                }

                FillRoundedRectAA(_frameCache, closeFill, closeX, buttonY, ButtonSize, ButtonSize, ButtonRadius);
                DrawRoundedOutlineAA(_frameCache, btnBorder, closeX, buttonY, ButtonSize, ButtonSize, ButtonRadius, 1f);
                _frameCache.DrawLine(closeIcon, closeX + 8, buttonY + 8, closeX + ButtonSize - 8, buttonY + ButtonSize - 8);
                _frameCache.DrawLine(closeIcon, closeX + 9, buttonY + 8, closeX + ButtonSize - 8, buttonY + ButtonSize - 9);
                _frameCache.DrawLine(closeIcon, closeX + ButtonSize - 8, buttonY + 8, closeX + 8, buttonY + ButtonSize - 8);
                _frameCache.DrawLine(closeIcon, closeX + ButtonSize - 9, buttonY + 8, closeX + 8, buttonY + ButtonSize - 9);

                if (!IsMaximized && !IsSnapped)
                {
                    Color gripColor = Active ? BorderColor : InactiveBorderColor;
                    for (int g = 1; g <= 3; g++)
                    {
                        int o = g * 4;
                        _frameCache.DrawLine(gripColor, winX + Width - o - 1, winY + Height - 3, winX + Width - 3, winY + Height - o - 1);
                    }
                }

                Color borderColor = Active ? ActiveBorderColor : InactiveBorderColor;

                if (IsMaximized)
                    _frameCache.DrawRectangle(borderColor, winX, winY, Width, Height);
                else
                    DrawRoundedOutlineAA(_frameCache, borderColor, winX, winY, Width, Height, WinRadius, 1f);

                _cacheDirty = false;
            }
        }

        private void DrawSnapPreview(Canvas canvas, Rectangle rect)
        {
            const int inset = 5;
            int width = rect.Width - inset * 2;
            int height = rect.Height - inset * 2;
            if (width <= 20 || height <= 20)
                return;

            int x = rect.X + inset;
            int y = rect.Y + inset;
            ControlVisuals.BoxCached(
                canvas,
                x,
                y,
                width,
                height,
                Color.FromArgb(82, ControlVisuals.Accent.R, ControlVisuals.Accent.G, ControlVisuals.Accent.B),
                ControlVisuals.Accent,
                10f);
            ControlVisuals.FillRoundedRectAA(
                canvas,
                Color.FromArgb(190, ControlVisuals.Accent.R, ControlVisuals.Accent.G, ControlVisuals.Accent.B),
                x + 10,
                y + 9,
                Math.Max(0, width - 20),
                4,
                2f);
        }

        private void SaveRestoreBounds()
        {
            if (!_hasRestoreBounds && !IsMaximized && !IsSnapped)
            {
                _restoreX = X;
                _restoreY = Y;
                _restoreWidth = Width;
                _restoreHeight = Height;
                _hasRestoreBounds = true;
            }
        }

        private void ApplyBounds(int newX, int newY, int newWidth, int newHeight)
        {
            int minW = Math.Max(140, MinimumWidth > 0 ? MinimumWidth : _minWidth);
            int minH = Math.Max(TitleBarHeight + 40, MinimumHeight > 0 ? MinimumHeight : _minHeight);

            X = newX;
            Y = newY;
            Width = Math.Max(minW, newWidth);
            Height = Math.Max(minH, newHeight);
            ScaleControlsToWindow();
            SizeChanged?.Invoke(Width, Height);
            _cacheDirty = true;
            Init.MarkSceneDirty();
        }

        public void Maximize(Canvas? canvas = null)
        {
            if (IsMaximized)
                return;

            SaveRestoreBounds();

            int screenW = canvas?.Width ?? Init.canvas?.Width ?? 1024;
            int screenH = canvas?.Height ?? Init.canvas?.Height ?? 768;
            int workH = Math.Max(TitleBarHeight + 60, screenH - TaskbarReserveHeight);

            IsMaximized = true;
            IsSnapped = false;
            ApplyBounds(0, 0, screenW, workH);
        }

        public void RestoreBounds()
        {
            if (!IsMaximized && !IsSnapped)
                return;

            IsMaximized = false;
            IsSnapped = false;

            if (_hasRestoreBounds)
            {
                ApplyBounds(_restoreX, _restoreY, _restoreWidth, _restoreHeight);
                _hasRestoreBounds = false;
            }
            else
            {
                UpdateSize();
                _cacheDirty = true;
                Init.MarkSceneDirty();
            }
        }

        public void ToggleMaximize(Canvas? canvas = null)
        {
            if (IsMaximized || IsSnapped)
                RestoreBounds();
            else
                Maximize(canvas);
        }

        public void UpdateSize()
        {
            if (IsMaximized || IsSnapped || Resizing)
                return;

            Font font = FontManager.UiFont;
            int titleWidth = MeasureText(Title ?? "", font);
            int minWidth = titleWidth + 126;

            int maxWidth = 0;
            int maxHeight = 0;

            for (int i = 0; i < Controls.Count; i++)
            {
                var c = Controls[i];

                if (c != null && c.Visible)
                {
                    int controlRight = c.X + c.Width;
                    int controlBottom = c.Y + c.Height;

                    if (controlRight > maxWidth)
                        maxWidth = controlRight;

                    if (controlBottom > maxHeight)
                        maxHeight = controlBottom;
                }
            }

            int calculatedWidth = maxWidth + PaddingX;
            int newWidth = calculatedWidth < minWidth ? minWidth : calculatedWidth;
            int newHeight = TitleBarHeight + ContentTop + maxHeight + PaddingY;

            _minWidth = newWidth;
            _minHeight = newHeight;

            if (newWidth != Width || newHeight != Height)
            {
                Width = newWidth;
                Height = newHeight;
                _cacheDirty = true;
            }
        }

        private void ScaleControlsToWindow()
        {
            if (_minWidth <= 0 || _minHeight <= 0 || Controls.Count == 0)
                return;

            float scaleX = (float)Width / _minWidth;
            int baseContentH = Math.Max(1, _minHeight - TitleBarHeight - ContentTop);
            int curContentH = Math.Max(1, Height - TitleBarHeight - ContentTop);
            float scaleY = (float)curContentH / baseContentH;

            for (int i = 0; i < Controls.Count; i++)
            {
                Control c = Controls[i];
                if (c == null) continue;

                c.X = (int)Math.Round(c.BaseX * scaleX);
                c.Y = (int)Math.Round(c.BaseY * scaleY);
                c.Width = Math.Max(1, (int)Math.Round(c.BaseWidth * scaleX));
                c.Height = Math.Max(1, (int)Math.Round(c.BaseHeight * scaleY));
                c.Invalidate();
            }
        }

        public void ApplyResizeCursor()
        {
            CursorManager.Set(ResizeCornerToCursor(_resizeCorner));
        }

        public CursorType GetHoverCursor(int mx, int my)
        {
            if (IsMinimized)
                return CursorType.Default;

            if (IconContains(mx, my))
                return CursorType.Default;

            if (!IsMaximized && !HasOpenPickerPopup)
            {
                ResizeCorner corner = GetResizeCornerAt(mx, my);
                if (corner != ResizeCorner.None)
                    return ResizeCornerToCursor(corner);
            }

            if (mx >= X && mx <= X + Width - 110 && my >= Y && my <= Y + TitleBarHeight)
                return CursorType.Move;

            return CursorType.Default;
        }

        private static CursorType ResizeCornerToCursor(ResizeCorner corner)
        {
            return corner switch
            {
                ResizeCorner.Top => CursorType.ResizeN,
                ResizeCorner.Bottom => CursorType.ResizeS,
                ResizeCorner.Left => CursorType.ResizeW,
                ResizeCorner.Right => CursorType.ResizeE,
                ResizeCorner.TopLeft => CursorType.ResizeNW,
                ResizeCorner.TopRight => CursorType.ResizeNE,
                ResizeCorner.BottomLeft => CursorType.ResizeSW,
                ResizeCorner.BottomRight => CursorType.ResizeSE,
                _ => CursorType.Default
            };
        }

        public void AddControl(Control control)
        {
            if (control == null) return;

            Controls.Add(control);
            UpdateSize();
        }

        public void SetContextMenu(ContextMenu menu)
        {
            ContextMenu?.Close();
            _systemMenu?.Close();
            ContextMenu = menu;
            ContextMenu?.Close();
        }

        public void ToggleSystemMenu(int screenW, int screenH)
        {
            if (IsMinimized || !Active || IsClosing)
                return;

            if (_systemMenu?.IsOpen == true)
            {
                _systemMenu.Close();
                return;
            }

            ContextMenu?.Close();
            Menu?.Close();
            Taskbar.MenuOpen = false;

            var menu = new ContextMenu();
            menu.AddItem("Geri Yükle", RestoreBounds, enabled: IsMaximized || IsSnapped);
            menu.AddItem("Simge Durumuna Küçült", () => WindowManager.Minimize(this));
            menu.AddItem("Ekranı Kapla", () => Maximize(Init.canvas),
                enabled: !IsMaximized);
            menu.AddSeparator();
            menu.AddItem("Kapat", BeginClose);
            _systemMenu = menu;
            _systemMenu.Show(X + 8, Y + TitleBarHeight, screenW, screenH);
        }

        public void HandleIconClick(int screenW, int screenH, bool systemMenuWasOpen)
        {
            if (IsMinimized || IsClosing)
                return;

            long now = AnimationTiming.NowMs;
            bool isDoubleClick = _lastIconClickAt >= 0 && now - _lastIconClickAt <= 500;
            _lastIconClickAt = isDoubleClick ? -1 : now;

            if (isDoubleClick)
            {
                BeginClose();
                return;
            }

            if (systemMenuWasOpen)
                _systemMenu?.Close();
            else
                ToggleSystemMenu(screenW, screenH);
        }

        public bool HandleContextMenuKey(KeyEvent keyEvent)
        {
            if (_systemMenu?.KeyPressed(keyEvent) == true)
                return true;
            return ContextMenu?.KeyPressed(keyEvent) == true;
        }

        public bool ContainsOpenContextMenu(int mouseX, int mouseY)
        {
            return ContextMenu?.Contains(mouseX, mouseY) == true ||
                   _systemMenu?.Contains(mouseX, mouseY) == true;
        }

        public void DrawContextMenuOverlay(Canvas canvas)
        {
            if (canvas == null || IsMinimized)
                return;

            ContextMenu?.Draw(canvas);
            _systemMenu?.Draw(canvas);
        }

        public bool HandleRightClick(int mx, int my, int screenW, int screenH)
        {
            _systemMenu?.Close();

            if (ContextMenu == null)
                return false;

            int clientLeft = X + 1;
            int clientTop = Y + TitleBarHeight + ContentTop;
            int clientRight = X + Width - 1;
            int clientBottom = Y + Height - 1;

            bool inClient = mx >= clientLeft && mx < clientRight && my >= clientTop && my < clientBottom;
            if (inClient)
            {
                Taskbar.MenuOpen = false;
                ContextMenu.Show(mx, my, screenW, screenH);
                return true;
            }

            ContextMenu.Close();
            return false;
        }

        // true dönerse bu karedeki tıklama menü tarafından yutuldu;
        // CheckControlsClick, pencere seçme ve sürüklemeyi atla.
        public bool UpdateInput()
        {
            if (IsMinimized || !Active || Dragging || Resizing)
            {
                Menu?.Close();
                ContextMenu?.Close();
                _systemMenu?.Close();
                return false;
            }

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool consumed = false;

            bool ctxConsumed = false;
            if (ContextMenu != null && ContextMenu.Visible && ContextMenu.IsOpen)
            {
                bool wasCtxOpen = ContextMenu.IsOpen;
                ctxConsumed = ContextMenu.Update();
                if (ContextMenu.IsOpen || wasCtxOpen || ContextMenu.Contains(mx, my))
                    Init.MarkSceneDirty();
            }

            bool systemMenuConsumed = false;
            if (_systemMenu != null && _systemMenu.Visible && _systemMenu.IsOpen)
            {
                bool wasSystemMenuOpen = _systemMenu.IsOpen;
                systemMenuConsumed = _systemMenu.Update();
                if (_systemMenu.IsOpen || wasSystemMenuOpen || _systemMenu.Contains(mx, my))
                    Init.MarkSceneDirty();
            }

            consumed = ctxConsumed || systemMenuConsumed;
            bool inputBlocked = consumed ||
                                (Menu?.IsOpen ?? false) ||
                                (ContextMenu?.IsOpen ?? false) ||
                                (_systemMenu?.IsOpen ?? false);

            if (Menu != null && Menu.Visible)
            {
                SyncMenu();
                bool wasOpen = Menu.IsOpen;
                consumed = Menu.Update();

                bool hot = Menu.IsOpen || Menu.Contains(mx, my);
                if (hot || _lastMenuHot || wasOpen)
                    Init.MarkSceneDirty();
                _lastMenuHot = hot;
            }

            for (int i = 0; i < Controls.Count; i++)
            {
                var inputControl = Controls[i];
                if (inputControl != null && inputControl.Visible)
                {
                    int ox = inputControl.X, oy = inputControl.Y;
                    inputControl.X = X + ox;
                    inputControl.Y = Y + TitleBarHeight + ContentTop + oy;
                    inputControl.UpdateInput(mx, my, MouseManager.LeftButton && !inputBlocked);
                    if (inputControl is Splitter)
                    {
                        inputControl.X -= X;
                        inputControl.Y -= Y + TitleBarHeight + ContentTop;
                    }
                    else
                    {
                        inputControl.X = ox;
                        inputControl.Y = oy;
                    }
                }

                if (Controls[i] is ScrollBar sb && sb.Visible)
                {
                    int ox = sb.X, oy = sb.Y;
                    sb.X = X + ox;
                    sb.Y = Y + TitleBarHeight + ContentTop + oy;

                    int before = sb.Value;
                    sb.Update(!inputBlocked);

                    bool hover = sb.Contains(mx, my);
                    sb.X = ox;
                    sb.Y = oy;

                    if (sb.Value != before || hover)
                        Init.MarkSceneDirty();
                }
                else if (Controls[i] is TabControl tc && tc.Visible)
                {
                    int ox = tc.X, oy = tc.Y;
                    int tabScreenX = X + ox;
                    int tabScreenY = Y + TitleBarHeight + ContentTop + oy;

                    tc.X = tabScreenX;
                    tc.Y = tabScreenY;

                    if (!inputBlocked)
                        tc.Update();

                    TabPage? page = tc.SelectedTab;
                    int bodyScreenY = tabScreenY + TabControl.TabHeaderHeight;

                    if (page != null)
                    {
                        for (int j = 0; j < page.Controls.Count; j++)
                        {
                            if (page.Controls[j] is RichTextBox rtb && rtb.Visible && !inputBlocked)
                            {
                                int rx = rtb.X, ry = rtb.Y;
                                rtb.X = tabScreenX + rx;
                                rtb.Y = bodyScreenY + ry;

                                rtb.UpdateSelection();

                                rtb.X = rx;
                                rtb.Y = ry;
                            }
                        }
                    }

                    tc.X = ox;
                    tc.Y = oy;
                }
                else if (Controls[i] is RichTextBox rtb && rtb.Visible && !inputBlocked)
                {
                    int rx = rtb.X, ry = rtb.Y;
                    rtb.X = X + rx;
                    rtb.Y = Y + TitleBarHeight + ContentTop + ry;

                    rtb.UpdateSelection();

                    rtb.X = rx;
                    rtb.Y = ry;
                }
            }

            return consumed;
        }

        public void Draw(Canvas canvas)
        {
            if (canvas == null || IsMinimized) return;

            if (Dragging)
            {
                if (_activeSnap != SnapTarget.None &&
                    _snapPreviewRect.Width > 0 &&
                    _snapPreviewRect.Height > 0)
                {
                    DrawSnapPreview(canvas, _snapPreviewRect);
                }
            }

            if (_cacheDirty || _frameCache == null)
                RebuildCache();

            float t = Math.Clamp(
                (AnimationTiming.NowMs - _animStart) / (float)AnimationTiming.TransitionDurationMs,
                0f,
                1f);

            if (_closing || t < 1f)
            {
                if (_closing && t >= 1f)
                {
                    CloseFinished = true;
                    return;
                }

                float eased = AnimationTiming.Ease(t);
                float k = _closing ? 1f - eased : eased;
                int opacity = (int)(255 * k);
                int yOffset = (int)((1f - k) * 8f);

                if (_frameCache != null && opacity > 0)
                    canvas.DrawCanvas(_frameCache, X - ShadowPadX, Y - ShadowPadTop + yOffset, (byte)opacity);

                Init.MarkSceneDirty();
                return;
            }

            if (_frameCache != null)
                canvas.DrawCanvas(_frameCache, X - ShadowPadX, Y - ShadowPadTop);

            int count = Controls.Count;
            int contentTop = ContentTop;

            // 1) Normal kontroller (DatePicker, ColorPicker, açık ComboBox hariç)
            for (int i = 0; i < count; i++)
            {
                var c = Controls[i];
                if (c == null || !c.Visible || !c.Enabled) continue;
                if (c is DatePicker || c is ColorPicker) continue;
                if (c is ComboBox cb && cb.IsDropped) continue;

                int originalX = c.X;
                int originalY = c.Y;

                c.X = X + originalX;
                c.Y = Y + TitleBarHeight + contentTop + originalY;

                c.Draw(canvas);

                c.X = originalX;
                c.Y = originalY;
            }

            // 2) Açık ComboBox'lar
            for (int i = 0; i < count; i++)
            {
                var c = Controls[i];
                if (c == null || !c.Visible || !c.Enabled) continue;
                if (c is not ComboBox cb || !cb.IsDropped) continue;

                int originalX = c.X;
                int originalY = c.Y;

                c.X = X + originalX;
                c.Y = Y + TitleBarHeight + contentTop + originalY;

                c.Draw(canvas);

                c.X = originalX;
                c.Y = originalY;
            }

            if (Menu != null && Menu.Visible)
            {
                SyncMenu();
                Menu.Draw(canvas);
                Menu.DrawPopups(canvas);
            }

            // 3) DatePicker / ColorPicker EN ÜSTTE
            for (int i = 0; i < count; i++)
            {
                var c = Controls[i];
                if (c == null || !c.Visible || !c.Enabled) continue;
                if (c is not DatePicker && c is not ColorPicker) continue;

                int originalX = c.X;
                int originalY = c.Y;

                c.X = X + originalX;
                c.Y = Y + TitleBarHeight + contentTop + originalY;

                c.Draw(canvas);

                c.X = originalX;
                c.Y = originalY;
            }

        }

        public bool Contains(int mx, int my) =>
            !IsMinimized && mx >= X && mx <= X + Width && my >= Y && my <= Y + Height;

        public bool TitleContains(int mx, int my) =>
            !IsMinimized && mx >= X && mx <= X + Width && my >= Y && my <= Y + TitleBarHeight;

        public bool IconContains(int mx, int my) =>
            !IsMinimized &&
            mx >= X + 10 && mx < X + 34 &&
            my >= Y + 10 && my < Y + 34;

        public bool CloseContains(int mx, int my)
        {
            int closeX = GetCloseButtonX(X);
            return !IsMinimized &&
                   mx >= closeX &&
                   mx <= closeX + ButtonSize &&
                   my >= Y + ButtonTop &&
                   my <= Y + ButtonTop + ButtonSize;
        }

        public bool MaximizeContains(int mx, int my)
        {
            int maxX = GetMaxButtonX(X);
            return !IsMinimized &&
                   mx >= maxX &&
                   mx <= maxX + ButtonSize &&
                   my >= Y + ButtonTop &&
                   my <= Y + ButtonTop + ButtonSize;
        }

        public bool MinimizeContains(int mx, int my)
        {
            int minX = GetMinButtonX(X);
            return !IsMinimized &&
                   mx >= minX &&
                   mx <= minX + ButtonSize &&
                   my >= Y + ButtonTop &&
                   my <= Y + ButtonTop + ButtonSize;
        }

        private ResizeCorner GetResizeCornerAt(int mx, int my)
        {
            if (IsMinimized || IsMaximized)
                return ResizeCorner.None;

            bool inLeft = mx >= X - 2 && mx <= X + ResizeCornerSize;
            bool inRight = mx >= X + Width - ResizeCornerSize && mx <= X + Width + 2;
            bool inTop = my >= Y - 2 && my <= Y + ResizeCornerSize;
            bool inBottom = my >= Y + Height - ResizeCornerSize && my <= Y + Height + 2;

            if (inTop && inLeft) return ResizeCorner.TopLeft;
            if (inTop && inRight) return ResizeCorner.TopRight;
            if (inBottom && inLeft) return ResizeCorner.BottomLeft;
            if (inBottom && inRight) return ResizeCorner.BottomRight;

            bool inVertical = my >= Y && my <= Y + Height;
            bool inHorizontal = mx >= X && mx <= X + Width;

            if (inVertical && mx >= X - 2 && mx <= X + ResizeEdgeSize) return ResizeCorner.Left;
            if (inVertical && mx >= X + Width - ResizeEdgeSize && mx <= X + Width + 2) return ResizeCorner.Right;
            if (inHorizontal && my >= Y - 2 && my <= Y + ResizeEdgeSize) return ResizeCorner.Top;
            if (inHorizontal && my >= Y + Height - ResizeEdgeSize && my <= Y + Height + 2) return ResizeCorner.Bottom;

            return ResizeCorner.None;
        }

        public bool ResizeContains(int mx, int my) => GetResizeCornerAt(mx, my) != ResizeCorner.None;

        public void StartResize(int mx, int my)
        {
            Menu?.Close();
            ContextMenu?.Close();
            _systemMenu?.Close();

            ResizeCorner corner = GetResizeCornerAt(mx, my);
            if (corner == ResizeCorner.None)
                return;

            IsSnapped = false;
            Resizing = true;
            _resizeCorner = corner;
            _resizeStartMouseX = mx;
            _resizeStartMouseY = my;
            _resizeStartX = X;
            _resizeStartY = Y;
            _resizeStartW = Width;
            _resizeStartH = Height;
            Init.MarkSceneDirty();
        }

        public void Resize(int mx, int my, Canvas canvas)
        {
            if (!Resizing || _resizeCorner == ResizeCorner.None)
                return;

            int dx = mx - _resizeStartMouseX;
            int dy = my - _resizeStartMouseY;

            int minW = Math.Max(140, MinimumWidth > 0 ? MinimumWidth : _minWidth);
            int minH = Math.Max(TitleBarHeight + 40, MinimumHeight > 0 ? MinimumHeight : _minHeight);
            int workH = Math.Max(TitleBarHeight + 60, canvas.Height - TaskbarReserveHeight);

            int newX = _resizeStartX;
            int newY = _resizeStartY;
            int newW = _resizeStartW;
            int newH = _resizeStartH;

            switch (_resizeCorner)
            {
                case ResizeCorner.Left:
                    newW = Math.Max(minW, _resizeStartW - dx);
                    newX = _resizeStartX + (_resizeStartW - newW);
                    break;

                case ResizeCorner.Right:
                    newW = Math.Max(minW, _resizeStartW + dx);
                    break;

                case ResizeCorner.Top:
                    newH = Math.Max(minH, _resizeStartH - dy);
                    newY = _resizeStartY + (_resizeStartH - newH);
                    break;

                case ResizeCorner.Bottom:
                    newH = Math.Max(minH, _resizeStartH + dy);
                    break;

                case ResizeCorner.TopLeft:
                    newW = Math.Max(minW, _resizeStartW - dx);
                    newX = _resizeStartX + (_resizeStartW - newW);

                    newH = Math.Max(minH, _resizeStartH - dy);
                    newY = _resizeStartY + (_resizeStartH - newH);
                    break;

                case ResizeCorner.TopRight:
                    newW = Math.Max(minW, _resizeStartW + dx);

                    newH = Math.Max(minH, _resizeStartH - dy);
                    newY = _resizeStartY + (_resizeStartH - newH);
                    break;

                case ResizeCorner.BottomLeft:
                    newW = Math.Max(minW, _resizeStartW - dx);
                    newX = _resizeStartX + (_resizeStartW - newW);

                    newH = Math.Max(minH, _resizeStartH + dy);
                    break;

                case ResizeCorner.BottomRight:
                    newW = Math.Max(minW, _resizeStartW + dx);
                    newH = Math.Max(minH, _resizeStartH + dy);
                    break;
            }

            if (newX < 0)
            {
                newW = Math.Max(minW, newW + newX);
                newX = 0;
            }

            if (newY < 0)
            {
                newH = Math.Max(minH, newH + newY);
                newY = 0;
            }

            if (newX + newW > canvas.Width)
                newW = Math.Max(minW, canvas.Width - newX);

            if (newY + newH > workH)
                newH = Math.Max(minH, workH - newY);

            if (newX != X || newY != Y || newW != Width || newH != Height)
            {
                X = newX;
                Y = newY;
                Width = newW;
                Height = newH;
                ScaleControlsToWindow();
                SizeChanged?.Invoke(Width, Height);
                _cacheDirty = true;
                Init.MarkSceneDirty();
            }
        }

        public void StopResize()
        {
            if (!Resizing)
                return;

            Resizing = false;
            _resizeCorner = ResizeCorner.None;
            _cacheDirty = true;
            Init.MarkSceneDirty();
        }

        private SnapTarget DetectSnapTarget(int mx, int my, int screenWidth, int workHeight)
        {
            int edgeThreshold = Math.Clamp(Math.Min(screenWidth, workHeight) / 24, 22, 40);
            int cornerThreshold = edgeThreshold + 10;
            bool nearLeft = mx <= edgeThreshold;
            bool nearRight = mx >= screenWidth - edgeThreshold;
            bool nearTop = my <= edgeThreshold;
            bool nearBottom = my >= workHeight - edgeThreshold;
            bool inLeftCorner = mx <= cornerThreshold;
            bool inRightCorner = mx >= screenWidth - cornerThreshold;
            bool inTopCorner = my <= cornerThreshold;
            bool inBottomCorner = my >= workHeight - cornerThreshold;

            if (inTopCorner && inLeftCorner) return SnapTarget.TopLeft;
            if (inTopCorner && inRightCorner) return SnapTarget.TopRight;
            if (inBottomCorner && inLeftCorner) return SnapTarget.BottomLeft;
            if (inBottomCorner && inRightCorner) return SnapTarget.BottomRight;

            if (nearTop)
                return my <= edgeThreshold / 2 ? SnapTarget.Maximize : SnapTarget.TopHalf;
            if (nearBottom)
                return SnapTarget.BottomHalf;

            int firstThird = workHeight / 3;
            int secondThird = firstThird * 2;
            if (nearLeft)
                return my >= firstThird && my < secondThird ? SnapTarget.LeftThird : SnapTarget.LeftHalf;
            if (nearRight)
                return my >= firstThird && my < secondThird ? SnapTarget.RightThird : SnapTarget.RightHalf;

            return SnapTarget.None;
        }

        private Rectangle GetSnapRectangle(SnapTarget target, int screenWidth, int workHeight)
        {
            int halfW = screenWidth / 2;
            int halfH = workHeight / 2;
            int thirdW = Math.Max(1, screenWidth / 3);

            return target switch
            {
                SnapTarget.LeftHalf => new Rectangle(0, 0, halfW, workHeight),
                SnapTarget.RightHalf => new Rectangle(halfW, 0, screenWidth - halfW, workHeight),
                SnapTarget.TopLeft => new Rectangle(0, 0, halfW, halfH),
                SnapTarget.TopRight => new Rectangle(halfW, 0, screenWidth - halfW, halfH),
                SnapTarget.BottomLeft => new Rectangle(0, halfH, halfW, workHeight - halfH),
                SnapTarget.BottomRight => new Rectangle(halfW, halfH, screenWidth - halfW, workHeight - halfH),
                SnapTarget.TopHalf => new Rectangle(0, 0, screenWidth, halfH),
                SnapTarget.BottomHalf => new Rectangle(0, halfH, screenWidth, workHeight - halfH),
                SnapTarget.LeftThird => new Rectangle(0, 0, thirdW, workHeight),
                SnapTarget.RightThird => new Rectangle(screenWidth - thirdW, 0, thirdW, workHeight),
                SnapTarget.Maximize => new Rectangle(0, 0, screenWidth, workHeight),
                _ => Rectangle.Empty
            };
        }

        public void SetSize(int width, int height)
        {
            Width = Math.Max(Math.Max(160, MinimumWidth), width);
            Height = Math.Max(Math.Max(120, MinimumHeight), height);
            ScaleControlsToWindow();
            SizeChanged?.Invoke(Width, Height);
            _cacheDirty = true;
            Init.MarkSceneDirty();
        }

        public void StartDrag(int mx, int my)
        {
            Menu?.Close();
            ContextMenu?.Close();
            _systemMenu?.Close();

            if ((IsMaximized || IsSnapped) && _hasRestoreBounds)
            {
                float ratioX = Width > 0 ? (float)(mx - X) / Width : 0.5f;
                int newW = _restoreWidth;
                int newH = _restoreHeight;
                int newX = Math.Max(0, mx - (int)(newW * ratioX));
                int newY = Math.Max(0, my - TitleBarHeight / 2);

                IsMaximized = false;
                IsSnapped = false;
                Width = newW;
                Height = newH;
                X = newX;
                Y = newY;
                _hasRestoreBounds = false;
                ScaleControlsToWindow();
                SizeChanged?.Invoke(Width, Height);
                _cacheDirty = true;
            }

            Dragging = true;
            _activeSnap = SnapTarget.None;
            _snapPreviewRect = Rectangle.Empty;
            dragOffsetX = mx - X;
            dragOffsetY = my - Y;
            dragX = X;
            dragY = Y;
            Init.MarkSceneDirty();
        }

        public void Drag(int mx, int my, Canvas canvas)
        {
            if (!Dragging) return;

            int screenWidth = canvas.Width;
            int screenHeight = canvas.Height;
            int workHeight = Math.Max(TitleBarHeight + 60, screenHeight - TaskbarReserveHeight);

            int targetX = mx - dragOffsetX;
            int targetY = my - dragOffsetY;

            targetX = Math.Max(0, Math.Min(targetX, Math.Max(0, screenWidth - Width)));
            targetY = Math.Max(0, Math.Min(targetY, Math.Max(0, workHeight - Height)));

            dragX = targetX;
            dragY = targetY;
            X = targetX;
            Y = targetY;

            _activeSnap = DetectSnapTarget(mx, my, screenWidth, workHeight);
            _snapPreviewRect = _activeSnap != SnapTarget.None
                ? GetSnapRectangle(_activeSnap, screenWidth, workHeight)
                : Rectangle.Empty;

            Init.MarkSceneDirty();
        }

        public void StopDrag()
        {
            if (!Dragging) return;

            Dragging = false;

            if (_activeSnap != SnapTarget.None &&
                _snapPreviewRect.Width > 0 &&
                _snapPreviewRect.Height > 0)
            {
                SaveRestoreBounds();
                IsMaximized = _activeSnap == SnapTarget.Maximize;
                IsSnapped = _activeSnap != SnapTarget.Maximize;
                ApplyBounds(_snapPreviewRect.X, _snapPreviewRect.Y, _snapPreviewRect.Width, _snapPreviewRect.Height);
            }
            else
            {
                X = dragX;
                Y = dragY;
                _cacheDirty = true;
                Init.MarkSceneDirty();
            }

            _activeSnap = SnapTarget.None;
            _snapPreviewRect = Rectangle.Empty;
        }

        public bool ContainsOpenPickerPopup(int mx, int my)
        {
            if (IsMinimized) return false;
            int contentTop = ContentTop;

            for (int i = Controls.Count - 1; i >= 0; i--)
            {
                var c = Controls[i];
                if (c == null || !c.Visible || !c.Enabled) continue;

                if (c is ColorPicker cp && cp.IsOpen)
                {
                    int absX = X + cp.X;
                    int absY = Y + TitleBarHeight + contentTop + cp.Y;
                    if (mx >= absX && mx <= absX + cp.PopupWidth &&
                        my >= absY && my <= absY + cp.Height + 156)
                        return true;
                }
                else if (c is DatePicker dp && dp.IsOpen)
                {
                    int absX = X + dp.X;
                    int absY = Y + TitleBarHeight + contentTop + dp.Y;
                    if (mx >= absX && mx <= absX + dp.PopupWidth &&
                        my >= absY && my <= absY + dp.Height + DatePicker.PopupHeight + 4)
                        return true;
                }
                else if (c is TabControl tc && tc.SelectedTab != null)
                {
                    int tabAbsX = X + tc.X;
                    int bodyAbsY = Y + TitleBarHeight + contentTop + tc.Y + TabControl.TabHeaderHeight;
                    var page = tc.SelectedTab;
                    for (int j = page.Controls.Count - 1; j >= 0; j--)
                    {
                        var pc = page.Controls[j];
                        if (pc == null || !pc.Visible) continue;

                        if (pc is ColorPicker tcp && tcp.IsOpen)
                        {
                            int pAbsX = tabAbsX + tcp.X;
                            int pAbsY = bodyAbsY + tcp.Y;
                            if (mx >= pAbsX && mx <= pAbsX + tcp.PopupWidth &&
                                my >= pAbsY && my <= pAbsY + tcp.Height + 156)
                                return true;
                        }
                        else if (pc is DatePicker tdp && tdp.IsOpen)
                        {
                            int pAbsX = tabAbsX + tdp.X;
                            int pAbsY = bodyAbsY + tdp.Y;
                            if (mx >= pAbsX && mx <= pAbsX + tdp.PopupWidth &&
                                my >= pAbsY && my <= pAbsY + tdp.Height + DatePicker.PopupHeight + 4)
                                return true;
                        }
                    }
                }
            }

            return false;
        }

        public bool HasOpenPickerPopup
        {
            get
            {
                if (IsMinimized)
                    return false;

                for (int i = 0; i < Controls.Count; i++)
                {
                    Control control = Controls[i];
                    if (control == null || !control.Visible)
                        continue;

                    if ((control is ColorPicker colorPicker && colorPicker.IsOpen) ||
                        (control is DatePicker datePicker && datePicker.IsOpen))
                    {
                        return true;
                    }

                    if (control is not TabControl tabControl || tabControl.SelectedTab == null)
                        continue;

                    var pageControls = tabControl.SelectedTab.Controls;
                    for (int j = 0; j < pageControls.Count; j++)
                    {
                        Control pageControl = pageControls[j];
                        if (pageControl == null || !pageControl.Visible)
                            continue;

                        if ((pageControl is ColorPicker pageColorPicker && pageColorPicker.IsOpen) ||
                            (pageControl is DatePicker pageDatePicker && pageDatePicker.IsOpen))
                        {
                            return true;
                        }
                    }
                }

                return false;
            }
        }

        public void ClearAllFocus()
        {
            ClearFocusRecursive(Controls);
        }

        private static void ClearFocusRecursive(IReadOnlyList<Control> controls)
        {
            for (int i = 0; i < controls.Count; i++)
            {
                Control? c = controls[i];
                if (c == null) continue;

                c.Focused = false;

                if (c is TabControl tabs)
                {
                    for (int t = 0; t < tabs.Tabs.Count; t++)
                        ClearFocusRecursive(tabs.Tabs[t].Controls);
                }
                else if (c is Panel panel)
                {
                    ClearFocusRecursive(panel.Children);
                }
                else if (c is GroupBox groupBox)
                {
                    ClearFocusRecursive(groupBox.Children);
                }
            }
        }

        private static void ClearControlFocus(Control control)
        {
            control.Focused = false;

            if (control is Panel panel)
            {
                foreach (Control child in panel.Children)
                    ClearControlFocus(child);
            }
            else if (control is GroupBox groupBox)
            {
                foreach (Control child in groupBox.Children)
                    ClearControlFocus(child);
            }
        }

        private bool TryClickContainerChildren(IReadOnlyList<Control> children, int containerAbsX, int containerAbsY, int mx, int my)
        {
            for (int j = children.Count - 1; j >= 0; j--)
            {
                Control child = children[j];
                if (child == null || !child.Visible) continue;

                int childAbsX = containerAbsX + child.X;
                int childAbsY = containerAbsY + child.Y;

                IReadOnlyList<Control>? nestedChildren = null;
                if (child is Panel innerPanel)
                    nestedChildren = innerPanel.Children;
                else if (child is GroupBox innerGroupBox)
                    nestedChildren = innerGroupBox.Children;

                if (nestedChildren != null &&
                    mx >= childAbsX && mx <= childAbsX + child.Width &&
                    my >= childAbsY && my <= childAbsY + child.Height)
                {
                    if (TryClickContainerChildren(nestedChildren, childAbsX, childAbsY, mx, my))
                        return true;
                }

                if (mx >= childAbsX && mx <= childAbsX + child.Width && my >= childAbsY && my <= childAbsY + child.Height)
                {
                    ClearAllFocus();
                    child.Focused = true;

                    if (child is ListBox listBox)
                    {
                        listBox.HandleAbsoluteClick(mx, my, childAbsX, childAbsY);
                        child.Focused = true;
                        return true;
                    }

                    if (child is ListView listView)
                    {
                        listView.HandleAbsoluteClick(mx, my, childAbsX, childAbsY);
                        child.Focused = true;
                        return true;
                    }

                    int ox = child.X, oy = child.Y;
                    child.X = childAbsX;
                    child.Y = childAbsY;

                    if (child is CalendarControl cal)
                        cal.RebuildCells();

                    child.ClickAt(mx, my);
                    child.X = ox;
                    child.Y = oy;
                    return true;
                }
            }

            return false;
        }

        public void CheckControlsClick(int mx, int my)
        {
            int contentTop = ContentTop;

            for (int i = Controls.Count - 1; i >= 0; i--)
            {
                if (Controls[i] is not TabControl tc || !tc.Visible) continue;

                TabPage? page = tc.SelectedTab;
                if (page == null) continue;

                int tabAbsX = X + tc.X;
                int tabAbsY = Y + TitleBarHeight + contentTop + tc.Y;
                Rectangle tabBody = tc.GetBodyRectAt(tabAbsX, tabAbsY);
                int bodyAbsY = tabAbsY + TabControl.TabHeaderHeight;
                int bodyAbsX = tabBody.X;

                for (int j = page.Controls.Count - 1; j >= 0; j--)
                {
                    var pc = page.Controls[j];
                    if (pc == null || !pc.Visible) continue;
                    if (pc is not DatePicker && pc is not ColorPicker) continue;

                    int pAbsX = bodyAbsX + pc.X;
                    int pAbsY = bodyAbsY + pc.Y;

                    bool contains = mx >= pAbsX && mx <= pAbsX + pc.Width &&
                                    my >= pAbsY && my <= pAbsY + pc.Height;

                    if (pc is ColorPicker cp && cp.IsOpen)
                        contains = mx >= pAbsX && mx <= pAbsX + cp.PopupWidth &&
                                   my >= pAbsY && my <= pAbsY + pc.Height + 156;
                    else if (pc is DatePicker dp && dp.IsOpen)
                        contains = mx >= pAbsX && mx <= pAbsX + dp.PopupWidth &&
                                   my >= pAbsY && my <= pAbsY + dp.Height + DatePicker.PopupHeight + 4;

                    if (!contains) continue;

                    ClearAllFocus();
                    pc.Focused = true;

                    int ox = pc.X, oy = pc.Y;
                    pc.X = pAbsX;
                    pc.Y = pAbsY;
                    pc.ClickAt(mx, my);
                    pc.X = ox;
                    pc.Y = oy;
                    return;
                }
            }

            // Açık ComboBox listesi dışına tıklandıysa kapat
            for (int i = Controls.Count - 1; i >= 0; i--)
            {
                if (Controls[i] is ComboBox cb && cb.IsDropped)
                {
                    int cbAbsX = X + cb.X;
                    int cbAbsY = Y + TitleBarHeight + contentTop + cb.Y;
                    int listBottom = cbAbsY + cb.Height + cb.Items.Count * 36;

                    if (!(mx >= cbAbsX && mx <= cbAbsX + cb.Width && my >= cbAbsY && my <= listBottom))
                        cb.CloseDropdown();
                }
            }

            // Tüm odakları temizle
            ClearAllFocus();

            int count = Controls.Count;

            // ===== EN ÜST KATMAN: DatePicker ve ColorPicker (popup'larıyla birlikte) =====
            for (int i = count - 1; i >= 0; i--)
            {
                var c = Controls[i];
                if (c == null || !c.Visible || !c.Enabled) continue;
                if (c is not DatePicker && c is not ColorPicker) continue;

                int absX = X + c.X;
                int absY = Y + TitleBarHeight + contentTop + c.Y;

                bool contains = mx >= absX && mx <= absX + c.Width && my >= absY && my <= absY + c.Height;

                if (c is ColorPicker cp && cp.IsOpen)
                    contains = mx >= absX && mx <= absX + cp.PopupWidth && my >= absY && my <= absY + c.Height + 156;
                else if (c is DatePicker dp && dp.IsOpen)
                    contains = mx >= absX && mx <= absX + dp.PopupWidth && my >= absY && my <= absY + c.Height + DatePicker.PopupHeight + 4;

                if (!contains) continue;

                c.Focused = true;

                int ox = c.X, oy = c.Y;
                c.X = absX;
                c.Y = absY;
                c.ClickAt(mx, my);
                c.X = ox;
                c.Y = oy;
                return;
            }

            // ===== Açık ComboBox listesine tıklama =====
            for (int i = count - 1; i >= 0; i--)
            {
                if (Controls[i] is ComboBox comboBox && comboBox.IsDropped)
                {
                    int cbAbsX = X + comboBox.X;
                    int cbAbsY = Y + TitleBarHeight + contentTop + comboBox.Y;
                    int listTop = cbAbsY + comboBox.Height;
                    int listBottom = listTop + comboBox.Items.Count * 36;

                    if (mx >= cbAbsX && mx <= cbAbsX + comboBox.Width && my >= listTop && my <= listBottom)
                    {
                        comboBox.HandleAbsoluteClick(X, Y + contentTop, mx, my);
                        return;
                    }
                }
            }

            // ===== Normal kontroller =====
            for (int i = count - 1; i >= 0; i--)
            {
                var c = Controls[i];

                if (c == null || !c.Visible || !c.Enabled) continue;
                if (c is DatePicker || c is ColorPicker) continue; // üst katmanda ele alındı

                int absX = X + c.X;
                int absY = Y + TitleBarHeight + contentTop + c.Y;

                bool containsControl = mx >= absX && mx <= absX + c.Width && my >= absY && my <= absY + c.Height;
                if (c is ColorPicker colorPicker && colorPicker.IsOpen)
                    containsControl = mx >= absX && mx <= absX + colorPicker.PopupWidth && my >= absY && my <= absY + c.Height + 156;
                else if (c is DatePicker datePicker && datePicker.IsOpen)
                    containsControl = mx >= absX && mx <= absX + datePicker.PopupWidth && my >= absY && my <= absY + c.Height + DatePicker.PopupHeight + 4;

                if (containsControl)
                {
                    c.Focused = true;

                    if (c is ListBox listBox)
                    {
                        listBox.HandleAbsoluteClick(mx, my, absX, absY);
                        c.Focused = true;
                        return;
                    }

                    if (c is ListView listView)
                    {
                        listView.HandleAbsoluteClick(mx, my, absX, absY);
                        c.Focused = true;
                        return;
                    }

                    if (c is CalendarControl cal)
                    {
                        int ox = cal.X, oy = cal.Y;
                        cal.X = absX;
                        cal.Y = absY;
                        cal.RebuildCells();
                        cal.ClickAt(mx, my);
                        cal.X = ox;
                        cal.Y = oy;
                        break;
                    }

                    if (c is TabControl tabControl)
                    {
                        int ox = tabControl.X, oy = tabControl.Y;
                        tabControl.X = absX;
                        tabControl.Y = absY;

                        tabControl.ClickAt(mx, my);

                        if (tabControl.IsPointInBody(absX, absY, mx, my))
                            tabControl.ClickPageControlAt(absX, absY, mx, my);

                        tabControl.X = ox;
                        tabControl.Y = oy;
                        return;
                    }

                    if (c is GroupBox gb)
                    {
                        if (TryClickContainerChildren(gb.Children, absX, absY, mx, my))
                            return;
                        c.ClickAt(mx, my);
                        break;
                    }

                    if (c is Panel pnl)
                    {
                        if (TryClickContainerChildren(pnl.Children, absX, absY, mx, my))
                            return;
                        c.ClickAt(mx, my);
                        break;
                    }

                    if (c is RichTextBox richTextBox)
                        richTextBox.ClickAt(mx, my);
                    else
                        c.ClickAt(mx, my);

                    break;
                }
            }
        }
    }
}
