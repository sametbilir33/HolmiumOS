using System;

namespace HolmiumOS.GUI
{
    internal static class AnimationTiming
    {
        internal const int TransitionDurationMs = 200;

        internal static long NowMs => Environment.TickCount64;

        internal static float Ease(float progress)
        {
            float t = Math.Clamp(progress, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
