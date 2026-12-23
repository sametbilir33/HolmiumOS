using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Rendering
{
    public sealed class RenderEngine
    {
        private readonly IDisplayBackend _display;
        private Canvas? _surface;
        private int _surfaceWidth;
        private int _surfaceHeight;
        private int _fpsFrameCount;
        private long _fpsWindowStartMs = Environment.TickCount64;

        public int FramesPerSecond { get; private set; }
        public long LastFrameTimeMs { get; private set; }

        public RenderEngine(IDisplayBackend display)
        {
            _display = display ?? throw new ArgumentNullException(nameof(display));
        }

        public bool TryAcquireSurface(out Canvas surface, out bool surfaceChanged)
        {
            surface = null!;
            surfaceChanged = false;

            if (!_display.TryAcquire(out Canvas? acquired) || acquired == null)
            {
                _surface = null;
                _surfaceWidth = 0;
                _surfaceHeight = 0;
                return false;
            }

            surfaceChanged = _surface == null ||
                             !ReferenceEquals(_surface, acquired) ||
                             _surfaceWidth != acquired.Width ||
                             _surfaceHeight != acquired.Height;

            _surface = acquired;
            _surfaceWidth = acquired.Width;
            _surfaceHeight = acquired.Height;
            surface = acquired;

            if (surfaceChanged)
                DirtyRectManager.MarkFullRedraw();

            return true;
        }

        public bool RenderFrame(bool isLoggedIn, bool forceBaseScene = false)
        {
            Canvas? surface = _surface;
            if (surface == null)
                return false;

            long startedAt = Environment.TickCount64;

            IReadOnlyList<Rectangle> dirtyRects = DirtyRectManager.Consume(surface.Width, surface.Height, out bool fullRedraw);
            if (!fullRedraw && dirtyRects.Count == 0 && !forceBaseScene)
                return true;

            SceneRenderer.Render(surface, isLoggedIn, forceBaseScene || fullRedraw);

            if (!_display.TryPresentDirty(surface, dirtyRects, fullRedraw))
            {
                _surface = null;
                return false;
            }

            LastFrameTimeMs = Environment.TickCount64 - startedAt;
            UpdateFps();

            return true;
        }

        private void UpdateFps()
        {
            _fpsFrameCount++;

            long now = Environment.TickCount64;
            long elapsed = now - _fpsWindowStartMs;

            if (elapsed >= 1000)
            {
                FramesPerSecond = (int)(_fpsFrameCount * 1000L / Math.Max(1L, elapsed));
                _fpsFrameCount = 0;
                _fpsWindowStartMs = now;
            }
        }
    }
}