using System;
using System.Drawing;
using System.IO;
using Cosmos.Kernel.System.Graphics;
using HolmiumOS.GUI.Controls;

namespace HolmiumOS.GUI.Apps
{
    public class BadApple : AppBase
    {
        public BadApple()
            : base("Bad Apple!! Oynatıcı")
        {
        }

        public override void Load()
        {
            if (this.Window == null)
            {
                return;
            }

            this.Window.Title = "Bad Apple!! Player";
            this.Window.SetSize(660, 560);

            byte[]? videoData = LoadVideoData();

            if (videoData is null)
            {
                return;
            }

            VideoPlayerControl player = new VideoPlayerControl(10, 10, videoData)
            {
                Width = 640,
                Height = 440
            };

            var playPauseBtn = new Button("Duraklat", 10, 462, 100, 32);
            playPauseBtn.ClickAction = () =>
            {
                player.IsPlaying = !player.IsPlaying;
                playPauseBtn.Text = player.IsPlaying ? "Duraklat" : "Oynat";
                Init.MarkSceneDirty();
            };

            var restartBtn = new Button("Basa Sar", 118, 462, 100, 32);
            restartBtn.ClickAction = () =>
            {
                player.Restart();
                Init.MarkSceneDirty();
            };

            var progressSlider = new Slider(230, 464, 420)
            {
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };
            player.ProgressSlider = progressSlider;

            this.Window.AddControl(player);
            this.Window.AddControl(playPauseBtn);
            this.Window.AddControl(restartBtn);
            this.Window.AddControl(progressSlider);
        }

        private static byte[]? LoadVideoData()
        {
            string[] paths =
{
    "/cdrom/Resources/bad_apple.bad"
};

            foreach (string path in paths)
            {
                try
                {
                    if (!File.Exists(path))
                    {
                        continue;
                    }

                    return File.ReadAllBytes(path);
                }
                catch
                {
                    // Bir sonraki yolu dene.
                }
            }

            return null;
        }
    }

    public class VideoPlayerControl : Control
    {
        private readonly byte[] fileData;

        private int fileOffset;

        private ushort width;

        private ushort height;

        private byte fps;

        private Color[]? pixelBuffer;

        private bool isLoaded;
        public bool IsPlaying { get; set; } = true;
        public Slider? ProgressSlider { get; set; }
        private long _lastFrameTickMs;

        public void Restart()
        {
            if (!isLoaded || pixelBuffer == null) return;
            fileOffset = 9;
            Array.Fill(pixelBuffer, Color.Black);
            IsPlaying = true;
            _lastFrameTickMs = Environment.TickCount64;
            if (ProgressSlider != null) ProgressSlider.Value = 0;
        }

        public VideoPlayerControl(
            int x,
            int y,
            byte[] videoData)
            : base(x, y, 160, 120)
        {
            fileData = videoData;

            if (fileData.Length < 9)
            {
                return;
            }

            fileOffset = 0;

            if (fileData[0] != (byte)'B' ||
                fileData[1] != (byte)'A' ||
                fileData[2] != (byte)'D' ||
                fileData[3] != (byte)'!')
            {
                return;
            }

            fileOffset = 4;

            width =
                (ushort)(
                    fileData[fileOffset] |
                    (fileData[fileOffset + 1] << 8));

            fileOffset += 2;

            height =
                (ushort)(
                    fileData[fileOffset] |
                    (fileData[fileOffset + 1] << 8));

            fileOffset += 2;

            fps =
                fileData[fileOffset];

            fileOffset++;

            Width = width;
            Height = height;

            pixelBuffer =
                new Color[width * height];

            for (int py = 0;
                 py < height;
                 py++)
            {
                for (int px = 0;
                     px < width;
                     px++)
                {
                    if (fileOffset >= fileData.Length)
                    {
                        break;
                    }

                    byte value =
                        fileData[fileOffset++];

                    int index =
                        (py * width) + px;

                    pixelBuffer[index] =
                        Color.FromArgb(
                            value,
                            value,
                            value);
                }
            }

            isLoaded = true;
        }

        private void ReadNextFrame()
        {
            if (!isLoaded ||
                pixelBuffer is null ||
                fileOffset >= fileData.Length)
            {
                return;
            }

            if (fileOffset + 4 > fileData.Length)
            {
                return;
            }

            uint diffCount =
                (uint)(
                    fileData[fileOffset] |
                    (fileData[fileOffset + 1] << 8) |
                    (fileData[fileOffset + 2] << 16) |
                    (fileData[fileOffset + 3] << 24));

            fileOffset += 4;

            for (uint i = 0;
                 i < diffCount;
                 i++)
            {
                if (fileOffset + 5 > fileData.Length)
                {
                    break;
                }

                ushort px =
                    (ushort)(
                        fileData[fileOffset] |
                        (fileData[fileOffset + 1] << 8));

                fileOffset += 2;

                ushort py =
                    (ushort)(
                        fileData[fileOffset] |
                        (fileData[fileOffset + 1] << 8));

                fileOffset += 2;

                byte value =
                    fileData[fileOffset++];

                if (px < width &&
                    py < height)
                {
                    int index =
                        (py * width) + px;

                    pixelBuffer[index] =
                        Color.FromArgb(
                            value,
                            value,
                            value);
                }
            }
        }

        public override void Click()
        {
        }

        public override void Draw(Canvas canvas)
        {
            if (IsPlaying && fileOffset < fileData.Length)
            {
                long now = Environment.TickCount64;
                int frameDelayMs = 1000 / Math.Max(1, (int)fps);
                if (now - _lastFrameTickMs >= frameDelayMs)
                {
                    _lastFrameTickMs = now;
                    ReadNextFrame();
                    if (ProgressSlider != null && fileData.Length > 9)
                        ProgressSlider.Value = (int)((long)(fileOffset - 9) * 100 / (fileData.Length - 9));
                }
                Init.MarkSceneDirty();
            }

            if (!isLoaded || pixelBuffer is null)
            {
                return;
            }

            int startX = X;
            int startY = Y;
            int destW = Math.Max(1, Width);
            int destH = Math.Max(1, Height);

            // Bilinear scaling for smooth output
            for (int dy = 0; dy < destH; dy++)
            {
                float fy = (float)dy * (height - 1) / Math.Max(1, destH - 1);
                int y0 = (int)fy;
                int y1 = Math.Min(height - 1, y0 + 1);
                float wy = fy - y0;
                int row0 = y0 * width;
                int row1 = y1 * width;
                int screenY = startY + dy;

                for (int dx = 0; dx < destW; dx++)
                {
                    float fx = (float)dx * (width - 1) / Math.Max(1, destW - 1);
                    int x0 = (int)fx;
                    int x1 = Math.Min(width - 1, x0 + 1);
                    float wx = fx - x0;

                    byte c00 = pixelBuffer[row0 + x0].R;
                    byte c10 = pixelBuffer[row0 + x1].R;
                    byte c01 = pixelBuffer[row1 + x0].R;
                    byte c11 = pixelBuffer[row1 + x1].R;

                    float top = c00 + (c10 - c00) * wx;
                    float bot = c01 + (c11 - c01) * wx;
                    byte val = (byte)Math.Clamp((int)(top + (bot - top) * wy), 0, 255);

                    canvas.DrawPoint(Color.FromArgb(val, val, val), startX + dx, screenY);
                }
            }
        }
    }
}
