using System;
using System.Collections.Generic;
using System.Drawing;

namespace HolmiumOS.GUI
{
    public static class DirtyRectManager
    {
        private static readonly List<Rectangle> _rects = new List<Rectangle>();
        public static bool FullRedraw { get; private set; } = true;

        // FPS & Render metrics
        public static int CurrentFps { get; private set; }
        public static long LastRenderMs { get; private set; }
        public static long LastDirtyPixels { get; private set; }
        public static int LastDirtyRectCount { get; private set; }

        private static int _frameCount;
        private static long _fpsWindowStartMs = Environment.TickCount64;

        public static void MarkFullRedraw()
        {
            FullRedraw = true;
            _rects.Clear();
        }

        public static void Add(Rectangle rect, int screenW, int screenH)
        {
            if (FullRedraw || rect.Width <= 0 || rect.Height <= 0)
                return;

            Rectangle screen = new Rectangle(0, 0, screenW, screenH);
            rect = Rectangle.Intersect(rect, screen);
            if (rect.IsEmpty)
                return;

            // Merge intersecting or touching rectangles
            for (int i = _rects.Count - 1; i >= 0; i--)
            {
                Rectangle existing = _rects[i];
                Rectangle inflated = new Rectangle(existing.X - 2, existing.Y - 2, existing.Width + 4, existing.Height + 4);
                if (inflated.IntersectsWith(rect))
                {
                    rect = Rectangle.Union(existing, rect);
                    _rects.RemoveAt(i);
                }
            }

            _rects.Add(rect);

            // If too many small rects accumulate, collapse to full redraw
            if (_rects.Count > 24)
            {
                MarkFullRedraw();
            }
        }

        public static void AddMove(Rectangle oldRect, Rectangle newRect, int screenW, int screenH)
        {
            Add(oldRect, screenW, screenH);
            Add(newRect, screenW, screenH);
        }

        public static IReadOnlyList<Rectangle> GetRects() => _rects;

        public static bool HasDirty => FullRedraw || _rects.Count > 0;

        public static void BeginFrame(int screenW, int screenH)
        {
            if (FullRedraw)
            {
                LastDirtyPixels = (long)screenW * screenH;
                LastDirtyRectCount = 1;
            }
            else
            {
                long px = 0;
                for (int i = 0; i < _rects.Count; i++)
                    px += (long)_rects[i].Width * _rects[i].Height;
                LastDirtyPixels = px;
                LastDirtyRectCount = _rects.Count;
            }
        }

        public static void EndFrame(long renderMs)
        {
            LastRenderMs = renderMs;
            _rects.Clear();
            FullRedraw = false;

            _frameCount++;
            long now = Environment.TickCount64;
            long elapsed = now - _fpsWindowStartMs;
            if (elapsed >= 1000)
            {
                CurrentFps = (int)(_frameCount * 1000L / Math.Max(1L, elapsed));
                _frameCount = 0;
                _fpsWindowStartMs = now;
            }
        }
    }
}
