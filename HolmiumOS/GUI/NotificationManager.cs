using HolmiumOS.GUI.Controls;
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

        private static Canvas BuildCardCache(Color accent)
        {
            int cacheW = NotificationWidth + ShadowPadX * 2;
            int cacheH = NotificationHeight + ShadowPadTop + ShadowPadBottom;

            Canvas card = new Canvas(cacheW, cacheH);
            card.Clear(Color.Transparent);

            int nx = ShadowPadX;
            int ny = ShadowPadTop;

            ControlVisuals.FillRoundedRectAA(card, ShadowColor, nx, ny + 3, NotificationWidth, NotificationHeight, CornerRadius);
            ControlVisuals.FillRoundedRectAA(card, BackgroundColor, nx, ny, NotificationWidth, NotificationHeight, CornerRadius);
            ControlVisuals.FillRoundedRectAA(card, accent, nx + 8, ny + 14, 4, NotificationHeight - 28, AccentBarRadius);
            ControlVisuals.DrawRoundedOutlineAA(card, BorderColor, nx, ny, NotificationWidth, NotificationHeight, CornerRadius);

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

        private static string FitText(string text, int maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (ControlVisuals.TextWidth(text) <= maxWidth) return text;

            string result = text;
            while (result.Length > 0 && ControlVisuals.TextWidth(result + "...") > maxWidth) result = result.Substring(0, result.Length - 1);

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

            int fontHeight = ControlVisuals.TextHeight();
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

                string title = FitText(item.Title, maxTextWidth);
                string message = FitText(item.Message, maxTextWidth);

                int titleY = y + 16;
                int messageY = titleY + fontHeight + 6;

                ControlVisuals.TextAt(canvas, title, Color.FromArgb(opacity, TitleColor), notificationX + 22, titleY);
                ControlVisuals.TextAt(canvas, message, Color.FromArgb(opacity, MessageColor), notificationX + 22, messageY);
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
