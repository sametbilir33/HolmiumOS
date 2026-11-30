using System;
using System.Drawing;
using System.IO;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public enum PictureBoxSizeMode
    {
        Normal,
        Stretch,
        Zoom,
        Center
    }

    public class PictureBox : Control
    {
        public Png? Image { get; set; }
        public PictureBoxSizeMode SizeMode { get; set; } = PictureBoxSizeMode.Zoom;
        public Color BackColor { get; set; } = ControlVisuals.Surface;
        public Color BorderColor { get; set; } = ControlVisuals.Border;
        public bool ShowBorder { get; set; } = true;
        public float CornerRadius { get; set; } = 8f;

        private const int Padding = 4;

        private Canvas? _pictureCache;
        private int _lastWidth;
        private int _lastHeight;
        private Png? _lastImage;
        private PictureBoxSizeMode _lastSizeMode;
        private int _lastBackArgb;
        private int _lastBorderArgb;
        private bool _lastShowBorder;
        private float _lastRadius;

        public PictureBox(int x, int y, int width, int height, Png? image = null)
            : base(x, y, width, height)
        {
            Image = image;
            _lastWidth = width;
            _lastHeight = height;
        }

        public bool LoadFromFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;

            using FileStream stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read
            );

            Image = new Png(stream);
            Invalidate();
            return true;
        }

        public override void Invalidate()
        {
            _lastWidth = -1;
            base.Invalidate();
        }

        private void GetDestinationRect(int imgW, int imgH, int areaW, int areaH, out int dx, out int dy, out int dw, out int dh)
        {
            dx = Padding;
            dy = Padding;
            dw = Math.Max(1, imgW);
            dh = Math.Max(1, imgH);

            if (areaW <= 0 || areaH <= 0 || imgW <= 0 || imgH <= 0)
                return;

            switch (SizeMode)
            {
                case PictureBoxSizeMode.Normal:
                    dx = Padding;
                    dy = Padding;
                    dw = imgW;
                    dh = imgH;
                    break;

                case PictureBoxSizeMode.Stretch:
                    dx = Padding;
                    dy = Padding;
                    dw = areaW;
                    dh = areaH;
                    break;

                case PictureBoxSizeMode.Center:
                    dx = Padding + (areaW - imgW) / 2;
                    dy = Padding + (areaH - imgH) / 2;
                    dw = imgW;
                    dh = imgH;
                    break;

                case PictureBoxSizeMode.Zoom:
                default:
                    float scaleX = (float)areaW / imgW;
                    float scaleY = (float)areaH / imgH;
                    float scale = Math.Min(scaleX, scaleY);
                    dw = Math.Max(1, (int)Math.Round(imgW * scale));
                    dh = Math.Max(1, (int)Math.Round(imgH * scale));
                    dx = Padding + (areaW - dw) / 2;
                    dy = Padding + (areaH - dh) / 2;
                    break;
            }
        }

        private void DrawPngIntoCache(Canvas target, Png png, int dx, int dy, int dw, int dh)
        {
            int srcW = (int)png.Width;
            int srcH = (int)png.Height;
            if (srcW <= 0 || srcH <= 0 || dw <= 0 || dh <= 0)
                return;

            if (SizeMode == PictureBoxSizeMode.Normal && dw == srcW && dh == srcH)
            {
                target.DrawImage(png, dx, dy);
                return;
            }

            int[]? raw = png.RawData;
            if (raw == null || raw.Length < srcW * srcH)
            {
                target.DrawImage(png, dx, dy);
                return;
            }

            int maxX = Math.Min(Width - Padding, dx + dw);
            int maxY = Math.Min(Height - Padding, dy + dh);
            int startX = Math.Max(Padding, dx);
            int startY = Math.Max(Padding, dy);

            for (int py = startY; py < maxY; py++)
            {
                int sy = Math.Clamp((int)((long)(py - dy) * srcH / dh), 0, srcH - 1);
                int rowOffset = sy * srcW;

                for (int px = startX; px < maxX; px++)
                {
                    int sx = Math.Clamp((int)((long)(px - dx) * srcW / dw), 0, srcW - 1);
                    int argb = raw[rowOffset + sx];
                    int a = (argb >> 24) & 0xFF;
                    if (a == 0)
                        continue;

                    int r = (argb >> 16) & 0xFF;
                    int g = (argb >> 8) & 0xFF;
                    int b = argb & 0xFF;

                    target.DrawPoint(Color.FromArgb(a, r, g, b), px, py);
                }
            }
        }

        private void RebuildCache()
        {
            if (_pictureCache == null || _pictureCache.Width != Width || _pictureCache.Height != Height)
                _pictureCache = new Canvas(Width, Height);

            _pictureCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);
            ControlVisuals.FillRoundedRectAA(_pictureCache, BackColor, 0, 0, Width, Height, effRadius);

            if (Image != null)
            {
                int innerW = Math.Max(1, Width - Padding * 2);
                int innerH = Math.Max(1, Height - Padding * 2);
                GetDestinationRect((int)Image.Width, (int)Image.Height, innerW, innerH, out int dx, out int dy, out int dw, out int dh);
                DrawPngIntoCache(_pictureCache, Image, dx, dy, dw, dh);
            }

            if (ShowBorder)
                ControlVisuals.DrawRoundedOutlineAA(_pictureCache, BorderColor, 0, 0, Width, Height, effRadius);

            _lastWidth = Width;
            _lastHeight = Height;
            _lastImage = Image;
            _lastSizeMode = SizeMode;
            _lastBackArgb = BackColor.ToArgb();
            _lastBorderArgb = BorderColor.ToArgb();
            _lastShowBorder = ShowBorder;
            _lastRadius = CornerRadius;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            bool needsRebuild = _cacheDirty ||
                _pictureCache == null ||
                _lastWidth != Width ||
                _lastHeight != Height ||
                _lastImage != Image ||
                _lastSizeMode != SizeMode ||
                _lastBackArgb != BackColor.ToArgb() ||
                _lastBorderArgb != BorderColor.ToArgb() ||
                _lastShowBorder != ShowBorder ||
                Math.Abs(_lastRadius - CornerRadius) > 0.001f;

            if (needsRebuild)
            {
                RebuildCache();
                _cacheDirty = false;
            }

            if (_pictureCache != null)
                canvas.DrawCanvas(_pictureCache, X, Y);
        }

        public override void Click()
        {
            Focused = true;
        }
    }
}