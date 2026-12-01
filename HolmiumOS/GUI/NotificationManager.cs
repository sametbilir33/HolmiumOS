using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI
{
    public static class NotificationManager
    {
        private static readonly List<Notification> notifications = new List<Notification>();

        private static bool wasLeftPressed = false;

        private const int NotificationWidth = 320;
        private const int NotificationHeight = 76;
        private const int MarginRight = 16;
        private const int MarginTop = 16;
        private const int SpacingY = 10;
        private const int MaxVisible = 4;

        private const float CornerRadius = 10f;
        private const float AccentBarRadius = 2f;

        private const int ShadowPadX = 4;
        private const int ShadowPadTop = 2;
        private const int ShadowPadBottom = 6;

        private static readonly Color BackgroundColor = Color.FromArgb(35, 35, 39);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color ShadowColor = Color.FromArgb(100, 0, 0, 0);
        private static readonly Color TitleColor = Color.FromArgb(246, 245, 244);
        private static readonly Color MessageColor = Color.FromArgb(190, 190, 198);

        private static readonly Color SuccessColor = Color.FromArgb(55, 190, 110);
        private static readonly Color WarningColor = Color.FromArgb(240, 180, 50);
        private static readonly Color ErrorColor = Color.FromArgb(230, 75, 75);
        private static readonly Color InfoColor = Color.FromArgb(53, 132, 228);

        private static Canvas? _successCardCache;
        private static Canvas? _warningCardCache;
        private static Canvas? _errorCardCache;
        private static Canvas? _infoCardCache;

        private static int GetScreenWidth(Canvas? canvas = null)
        {
            if (canvas != null)
                return (int)canvas.Mode.Width;

            if (Init.canvas != null)
                return (int)Init.canvas.Mode.Width;

            return 0;
        }

        private static int GetNotificationX(int screenWidth)
        {
            return Math.Max(MarginRight, screenWidth - NotificationWidth - MarginRight);
        }

        private static void GetNotificationPosition(Notification item, int baseX, int baseY, out int x, out int y)
        {
            float progress = item.IsDismissing ? item.DismissProgress : item.EntranceProgress;
            float offset = item.IsDismissing
                ? 36f * AnimationTiming.Ease(progress)
                : 36f * (1f - AnimationTiming.Ease(progress));

            x = baseX + (int)Math.Round(offset);
            y = baseY;
        }

        private static byte GetNotificationOpacity(Notification item)
        {
            float progress = item.IsDismissing
                ? 1f - AnimationTiming.Ease(item.DismissProgress)
                : AnimationTiming.Ease(item.EntranceProgress);
            return (byte)Math.Clamp((int)(255f * progress), 0, 255);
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

        private static Canvas BuildCardCache(Color accent)
        {
            int cacheW = NotificationWidth + ShadowPadX * 2;
            int cacheH = NotificationHeight + ShadowPadTop + ShadowPadBottom;

            Canvas card = new Canvas(cacheW, cacheH);
            card.Clear(Color.Transparent);

            int nx = ShadowPadX;
            int ny = ShadowPadTop;

            FillRoundedRectAA(card, ShadowColor, nx, ny + 3, NotificationWidth, NotificationHeight, CornerRadius);
            FillRoundedRectAA(card, BackgroundColor, nx, ny, NotificationWidth, NotificationHeight, CornerRadius);
            FillRoundedRectAA(card, accent, nx + 8, ny + 14, 4, NotificationHeight - 28, AccentBarRadius);
            DrawRoundedOutlineAA(card, BorderColor, nx, ny, NotificationWidth, NotificationHeight, CornerRadius, 1f);

            return card;
        }

        private static void EnsureCaches()
        {
            _successCardCache ??= BuildCardCache(SuccessColor);
            _warningCardCache ??= BuildCardCache(WarningColor);
            _errorCardCache ??= BuildCardCache(ErrorColor);
            _infoCardCache ??= BuildCardCache(InfoColor);
        }

        private static Canvas? GetCardCache(NotificationType type)
        {
            switch (type)
            {
                case NotificationType.Success:
                    return _successCardCache;
                case NotificationType.Warning:
                    return _warningCardCache;
                case NotificationType.Error:
                    return _errorCardCache;
                default:
                    return _infoCardCache;
            }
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

        private static string FitText(string text, Font font, int maxWidth)
        {
            if (string.IsNullOrEmpty(text))
                return "";

            if (MeasureText(font, text) <= maxWidth)
                return text;

            string result = text;

            while (result.Length > 0 && MeasureText(font, result + "...") > maxWidth)
                result = result.Substring(0, result.Length - 1);

            return result + "...";
        }

        public static void Add(string title, string message, NotificationType type = NotificationType.Info, int durationSeconds = 5)
        {
            notifications.Add(new Notification(title, message, type, durationSeconds));
            Init.MarkSceneDirty();
        }

        public static void Add(Notification notification)
        {
            if (notification != null)
            {
                notifications.Add(notification);
                Init.MarkSceneDirty();
            }
        }

        public static bool Contains(int mx, int my, Canvas? canvas = null)
        {
            int screenWidth = GetScreenWidth(canvas);
            if (screenWidth <= 0)
                return false;

            int x = GetNotificationX(screenWidth);
            int visibleCount = Math.Min(notifications.Count, MaxVisible);

            for (int i = 0; i < visibleCount; i++)
            {
                Notification item = notifications[i];
                if (item.IsDismissing)
                    continue;

                GetNotificationPosition(
                    item,
                    x,
                    MarginTop + i * (NotificationHeight + SpacingY),
                    out int notificationX,
                    out int y);

                if (mx >= notificationX && mx < notificationX + NotificationWidth &&
                    my >= y && my < y + NotificationHeight)
                    return true;
            }

            return false;
        }

        public static void UpdateMouse(Canvas? canvas = null)
        {
            bool leftPressed = MouseManager.LeftButton;
            int screenWidth = GetScreenWidth(canvas);

            if (leftPressed && !wasLeftPressed && notifications.Count > 0 && screenWidth > 0)
            {
                int mx = (int)MouseManager.X;
                int my = (int)MouseManager.Y;
                int x = GetNotificationX(screenWidth);
                int visibleCount = Math.Min(notifications.Count, MaxVisible);

                for (int i = 0; i < visibleCount; i++)
                {
                    Notification item = notifications[i];
                    if (item.IsDismissing)
                        continue;

                    GetNotificationPosition(
                        item,
                        x,
                        MarginTop + i * (NotificationHeight + SpacingY),
                        out int notificationX,
                        out int notificationY);

                    if (mx >= notificationX && mx < notificationX + NotificationWidth &&
                        my >= notificationY && my < notificationY + NotificationHeight)
                    {
                        item.BeginDismiss();
                        Init.MarkSceneDirty();
                        break;
                    }
                }
            }

            wasLeftPressed = leftPressed;
        }

        public static void Update()
        {
            bool animationActive = false;
            bool removed = false;

            for (int i = notifications.Count - 1; i >= 0; i--)
            {
                Notification item = notifications[i];
                item.UpdateTimer();

                if (!item.IsDismissing && item.IsExpired)
                    item.BeginDismiss();

                if (item.IsDismissing)
                {
                    if (item.DismissAnimationComplete)
                    {
                        notifications.RemoveAt(i);
                        removed = true;
                    }
                    else
                        animationActive = true;
                }
                else if (item.EntranceProgress < 1f)
                    animationActive = true;
            }

            if (animationActive || removed)
                Init.MarkSceneDirty();
        }

        public static void Draw(Canvas canvas)
        {
            if (canvas == null || notifications.Count == 0)
                return;

            EnsureCaches();

            int screenWidth = GetScreenWidth(canvas);
            int x = GetNotificationX(screenWidth);

            Font font = FontManager.UiFont;
            int fontHeight = GetFontHeight(font);
            int maxTextWidth = NotificationWidth - 36;

            int visibleCount = Math.Min(notifications.Count, MaxVisible);

            for (int i = 0; i < visibleCount; i++)
            {
                Notification item = notifications[i];
                GetNotificationPosition(
                    item,
                    x,
                    MarginTop + i * (NotificationHeight + SpacingY),
                    out int notificationX,
                    out int y);
                byte opacity = GetNotificationOpacity(item);

                Canvas? cardCache = GetCardCache(item.Type);
                if (cardCache != null)
                    canvas.DrawCanvas(cardCache, notificationX - ShadowPadX, y - ShadowPadTop, opacity);

                string title = FitText(item.Title, font, maxTextWidth);
                string message = FitText(item.Message, font, maxTextWidth);

                int titleY = y + 16;
                int messageY = titleY + fontHeight + 6;

                DrawText(canvas, title, font, Color.FromArgb(opacity, TitleColor), notificationX + 22, titleY);
                DrawText(canvas, message, font, Color.FromArgb(opacity, MessageColor), notificationX + 22, messageY);
            }
        }

        public static void Clear()
        {
            if (notifications.Count > 0)
            {
                notifications.Clear();
                Init.MarkSceneDirty();
            }
        }
    }
}
