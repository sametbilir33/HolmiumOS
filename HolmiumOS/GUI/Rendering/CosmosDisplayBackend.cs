using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Rendering
{
    public sealed class CosmosDisplayBackend : IDisplayBackend
    {
        private readonly DirtyDisplayPresenter _presenter = new DirtyDisplayPresenter();

        public bool TryAcquire(out Canvas? surface)
        {
            try
            {
                surface = Canvas.GetFullScreen();
                return surface != null;
            }
            catch (InvalidOperationException)
            {
                surface = null;
                return false;
            }
        }

        public bool TryPresentDirty(Canvas surface, IReadOnlyList<Rectangle> dirtyRects, bool fullRedraw)
        {
            if (surface == null)
                return false;

            return _presenter.Present(surface, dirtyRects, fullRedraw);
        }
    }
}