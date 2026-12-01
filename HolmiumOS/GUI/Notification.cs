using System;

namespace HolmiumOS.GUI
{
    public enum NotificationType
    {
        Success,
        Warning,
        Error,
        Info
    }

    public class Notification
    {
        private const int EntranceDurationMs = AnimationTiming.TransitionDurationMs;
        private const int DismissDurationMs = AnimationTiming.TransitionDurationMs;

        public string Title { get; set; }
        public string Message { get; set; }
        public NotificationType Type { get; set; }
        public int DurationSeconds { get; set; }
        public byte StartSecond { get; set; }
        public int ElapsedSeconds { get; private set; }
        private byte lastSecond;
        private readonly long createdAtMs;
        private long dismissStartedAtMs;
        private bool isDismissing;

        public Notification(
            string title,
            string message,
            NotificationType type = NotificationType.Info,
            int durationSeconds = 5)
        {
            Title = title ?? "Bildirim";
            Message = message ?? "";
            Type = type;
            DurationSeconds = durationSeconds;

            StartSecond = (byte)DateTime.Now.Second;
            lastSecond = StartSecond;
            ElapsedSeconds = 0;
            createdAtMs = AnimationTiming.NowMs;
        }

        public bool IsDismissing => isDismissing;

        public float EntranceProgress => GetProgress(createdAtMs, EntranceDurationMs);

        public float DismissProgress =>
            isDismissing ? GetProgress(dismissStartedAtMs, DismissDurationMs) : 0f;

        public bool DismissAnimationComplete =>
            isDismissing && DismissProgress >= 1f;

        public void BeginDismiss()
        {
            if (isDismissing)
                return;

            isDismissing = true;
            dismissStartedAtMs = AnimationTiming.NowMs;
        }

        private static float GetProgress(long startMs, int durationMs)
        {
            return Math.Clamp((AnimationTiming.NowMs - startMs) / (float)durationMs, 0f, 1f);
        }

        public void UpdateTimer()
        {
            byte currentSecond = (byte)DateTime.Now.Second;

            if (currentSecond != lastSecond)
            {
                ElapsedSeconds++;
                lastSecond = currentSecond;
            }
        }

        public bool IsExpired => ElapsedSeconds >= DurationSeconds;
    }
}