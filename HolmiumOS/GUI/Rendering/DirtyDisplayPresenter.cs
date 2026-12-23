using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.HAL.Devices.Display;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Rendering
{
    public sealed class DirtyDisplayPresenter
    {
        public bool Present(Canvas canvas, IReadOnlyList<Rectangle> dirtyRects, bool fullRedraw)
        {
            if (canvas == null)
                return false;

            DisplayDevice? device = DisplayManager.Primary;
            if (device == null || device.IsWithdrawn || !device.TryGetFacet<IDisplay>(out IDisplay? display) || display == null)
                return false;

            var mode = display.Mode;
            var framebuffer = display.Framebuffer;
            int[]? source = canvas.GetBuffer();

            if (framebuffer == null || source == null || mode.BitsPerPixel != 32 || mode.Pitch <= 0 || mode.Pitch % 4 != 0)
                return false;

            int pitchPixels = mode.Pitch / 4;
            int copyWidth = Math.Min(canvas.Width, mode.Width);
            int copyHeight = Math.Min(canvas.Height, mode.Height);

            if (copyWidth <= 0 || copyHeight <= 0)
                return false;

            if (framebuffer.Length < (ulong)mode.Height * (ulong)mode.Pitch || source.Length < canvas.Width * canvas.Height)
                return false;

            try
            {
                Span<int> target = framebuffer.As<int>();

                if (fullRedraw)
                {
                    for (int y = 0; y < copyHeight; y++)
                    {
                        int srcIdx = y * canvas.Width;
                        int dstIdx = y * pitchPixels;
                        source.AsSpan(srcIdx, copyWidth).CopyTo(target.Slice(dstIdx, copyWidth));
                    }

                    if (!device.IsWithdrawn)
                        display.Flush(0, 0, copyWidth, copyHeight);

                    return true;
                }

                if (dirtyRects == null || dirtyRects.Count == 0)
                    return true;

                Rectangle bounds = new Rectangle(0, 0, copyWidth, copyHeight);

                for (int i = 0; i < dirtyRects.Count; i++)
                {
                    Rectangle rect = Rectangle.Intersect(dirtyRects[i], bounds);
                    if (rect.IsEmpty)
                        continue;

                    for (int y = rect.Top; y < rect.Bottom; y++)
                    {
                        int sourceIndex = y * canvas.Width + rect.Left;
                        int targetIndex = y * pitchPixels + rect.Left;
                        source.AsSpan(sourceIndex, rect.Width).CopyTo(target.Slice(targetIndex, rect.Width));
                    }

                    if (!device.IsWithdrawn)
                        display.Flush(rect.X, rect.Y, rect.Width, rect.Height);
                }

                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }
}