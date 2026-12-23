using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Rendering
{
    public interface IDisplayBackend
    {
        bool TryAcquire(out Canvas? surface);
        bool TryPresentDirty(Canvas surface, IReadOnlyList<Rectangle> dirtyRects, bool fullRedraw);
    }
}