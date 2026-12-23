using System;
using System.Collections.Generic;
using System.Drawing;

namespace HolmiumOS.GUI.Rendering
{
    public static class DirtyRectManager
    {
        private const int MaxRects = 64;
        private static readonly Rectangle[] _rects = new Rectangle[MaxRects];
        private static readonly List<Rectangle> _snapshot = new List<Rectangle>(MaxRects);
        private static int _count;

        public static bool IsFullRedraw { get; private set; } = true;
        public static int Count => _count;

        public static void MarkFullRedraw()
        {
            IsFullRedraw = true;
            _count = 0;
        }

        public static void Add(Rectangle rect, int screenWidth, int screenHeight)
        {
            if (IsFullRedraw || screenWidth <= 0 || screenHeight <= 0)
                return;

            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            Rectangle bounds = new Rectangle(0, 0, screenWidth, screenHeight);
            Rectangle clipped = Rectangle.Intersect(rect, bounds);
            if (clipped.IsEmpty)
                return;

            for (int i = 0; i < _count; i++)
            {
                Rectangle existing = _rects[i];
                if (existing.Contains(clipped))
                    return;

                if (clipped.Contains(existing))
                {
                    _rects[i] = clipped;
                    MergeFromIndex(i);
                    return;
                }

                if (ShouldMerge(existing, clipped))
                {
                    _rects[i] = Rectangle.Union(existing, clipped);
                    MergeFromIndex(i);
                    return;
                }
            }

            if (_count < MaxRects)
            {
                _rects[_count++] = clipped;
                return;
            }

            MarkFullRedraw();
        }

        public static IReadOnlyList<Rectangle> Consume(int screenWidth, int screenHeight, out bool fullRedraw)
        {
            _snapshot.Clear();
            fullRedraw = IsFullRedraw;

            if (fullRedraw)
            {
                if (screenWidth > 0 && screenHeight > 0)
                    _snapshot.Add(new Rectangle(0, 0, screenWidth, screenHeight));
            }
            else
            {
                for (int i = 0; i < _count; i++)
                    _snapshot.Add(_rects[i]);
            }

            _count = 0;
            IsFullRedraw = false;
            return _snapshot;
        }

        private static bool ShouldMerge(Rectangle a, Rectangle b)
        {
            const int gap = 16;
            int ax2 = a.Right + gap;
            int ay2 = a.Bottom + gap;
            int bx2 = b.Right + gap;
            int by2 = b.Bottom + gap;

            return a.X - gap <= bx2 && ax2 >= b.X - gap &&
                   a.Y - gap <= by2 && ay2 >= b.Y - gap;
        }

        private static void MergeFromIndex(int index)
        {
            Rectangle current = _rects[index];
            for (int i = _count - 1; i >= 0; i--)
            {
                if (i == index)
                    continue;

                if (ShouldMerge(current, _rects[i]))
                {
                    current = Rectangle.Union(current, _rects[i]);
                    int last = --_count;
                    _rects[i] = _rects[last];
                    if (last == index)
                        index = i;
                }
            }
            _rects[index] = current;
        }
    }
}