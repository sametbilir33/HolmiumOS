using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI
{
    public sealed class BitmapIcon
    {
        private readonly Color[] _pixels;
        private readonly Dictionary<int, Canvas> _scaledCanvases = new Dictionary<int, Canvas>();

        public int Width { get; }
        public int Height { get; }

        private BitmapIcon(int width, int height, Color[] pixels)
        {
            Width = width;
            Height = height;
            _pixels = pixels;
        }

        public static BitmapIcon Load(string path)
        {
            using FileStream stream = File.OpenRead(path);
            Png png = new Png(stream);
            int width = (int)png.Width;
            int height = (int)png.Height;
            int[]? rawData = png.RawData;

            if (width <= 0 || width > 1024 || height <= 0 || height > 1024 ||
                rawData == null || rawData.Length < width * height)
            {
                throw new InvalidDataException("Invalid or unsupported PNG icon: " + path);
            }

            var pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                int argb = rawData[i];
                pixels[i] = Color.FromArgb(
                    (argb >> 24) & 0xFF,
                    (argb >> 16) & 0xFF,
                    (argb >> 8) & 0xFF,
                    argb & 0xFF);
            }

            return new BitmapIcon(width, height, pixels);
        }

        internal BitmapIcon CropRegion(int x, int y, int width, int height)
        {
            if (x < 0 || y < 0 || width <= 0 || height <= 0 ||
                width > Width || height > Height || x > Width - width || y > Height - height)
            {
                throw new ArgumentOutOfRangeException(nameof(x), "Icon region is outside the atlas.");
            }

            var pixels = new Color[width * height];
            for (int row = 0; row < height; row++)
                Array.Copy(_pixels, (y + row) * Width + x, pixels, row * width, width);

            return new BitmapIcon(width, height, pixels);
        }

        public void Draw(Canvas canvas, int x, int y, int size)
        {
            if (canvas == null || size <= 0)
                return;

            if (!_scaledCanvases.TryGetValue(size, out Canvas? scaled))
            {
                scaled = new Canvas(size, size);
                scaled.Clear(Color.Transparent);

                for (int py = 0; py < size; py++)
                {
                    float sourceY = ((py + 0.5f) * Height / size) - 0.5f;
                    for (int px = 0; px < size; px++)
                    {
                        float sourceX = ((px + 0.5f) * Width / size) - 0.5f;
                        scaled.DrawPoint(SampleBilinear(sourceX, sourceY), px, py);
                    }
                }

                _scaledCanvases[size] = scaled;
            }

            canvas.DrawCanvas(scaled, x, y);
        }

        private Color SampleBilinear(float x, float y)
        {
            x = Math.Clamp(x, 0f, Width - 1f);
            y = Math.Clamp(y, 0f, Height - 1f);
            int x0 = (int)x;
            int y0 = (int)y;
            int x1 = Math.Min(x0 + 1, Width - 1);
            int y1 = Math.Min(y0 + 1, Height - 1);
            float tx = x - x0;
            float ty = y - y0;

            float alpha = 0f;
            float red = 0f;
            float green = 0f;
            float blue = 0f;

            Accumulate(_pixels[y0 * Width + x0], (1f - tx) * (1f - ty), ref alpha, ref red, ref green, ref blue);
            Accumulate(_pixels[y0 * Width + x1], tx * (1f - ty), ref alpha, ref red, ref green, ref blue);
            Accumulate(_pixels[y1 * Width + x0], (1f - tx) * ty, ref alpha, ref red, ref green, ref blue);
            Accumulate(_pixels[y1 * Width + x1], tx * ty, ref alpha, ref red, ref green, ref blue);

            if (alpha <= 0f)
                return Color.Transparent;

            return Color.FromArgb(
                Math.Clamp((int)Math.Round(alpha * 255f), 0, 255),
                Math.Clamp((int)Math.Round(red / alpha), 0, 255),
                Math.Clamp((int)Math.Round(green / alpha), 0, 255),
                Math.Clamp((int)Math.Round(blue / alpha), 0, 255));
        }

        private static void Accumulate(
            Color color,
            float weight,
            ref float alpha,
            ref float red,
            ref float green,
            ref float blue)
        {
            float weightedAlpha = color.A / 255f * weight;
            alpha += weightedAlpha;
            red += color.R * weightedAlpha;
            green += color.G * weightedAlpha;
            blue += color.B * weightedAlpha;
        }
    }

    public static class AppIconLibrary
    {
        private const string IconAtlasPath = "/cdrom/Resources/Icons/icon-atlas.png";
        private const int AtlasIconSize = 48;
        private const int AtlasColumns = 6;

        private static readonly Dictionary<string, string> AppIcons = new Dictionary<string, string>
        {
            ["Settings"] = "settings",
            ["About"] = "about",
            ["Clock"] = "clock",
            ["FileManager"] = "filemanager",
            ["Stopwatch"] = "stopwatch",
            ["Login"] = "login",
            ["MessageBox"] = "messagebox",
            ["TaskManager"] = "taskmanager",
            ["Notepad"] = "notepad",
            ["Calculator"] = "calculator",
            ["Showcase"] = "showcase",
            ["DesktopBackground"] = "wallpaper",
            ["ImageViewer"] = "imageviewer",
            ["CalendarApp"] = "calendar",
            ["Spreadsheet"] = "spreadsheet",
            ["NumberGuess"] = "numberguess"
        };

        private static readonly Dictionary<string, int> IconIndices = new Dictionary<string, int>
        {
            ["settings"] = 0,
            ["about"] = 1,
            ["clock"] = 2,
            ["filemanager"] = 3,
            ["stopwatch"] = 4,
            ["login"] = 5,
            ["messagebox"] = 6,
            ["taskmanager"] = 7,
            ["notepad"] = 8,
            ["calculator"] = 9,
            ["showcase"] = 10,
            ["wallpaper"] = 11,
            ["imageviewer"] = 12,
            ["calendar"] = 13,
            ["spreadsheet"] = 14,
            ["numberguess"] = 15,
            ["disk"] = 16,
            ["reboot"] = 17,
            ["shutdown"] = 18,
            ["file"] = 19,
            ["folder"] = 20,
            ["imagefile"] = 21,
            ["application"] = 22
        };

        private static readonly Dictionary<string, BitmapIcon> Icons = new Dictionary<string, BitmapIcon>();
        private static BitmapIcon? _atlas;

        public static BitmapIcon GetAppIcon(string appTypeName)
        {
            if (!AppIcons.TryGetValue(appTypeName, out string? key))
            {
                Console.WriteLine("No app icon mapping for " + appTypeName + "; using generic icon.");
                key = "application";
            }

            return GetIcon(key);
        }

        public static BitmapIcon GetIcon(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("An icon key is required.", nameof(key));

            if (!Icons.TryGetValue(key, out BitmapIcon? icon))
            {
                if (!IconIndices.TryGetValue(key, out int index))
                    throw new KeyNotFoundException("No icon atlas entry exists for " + key + ".");

                _atlas ??= BitmapIcon.Load(IconAtlasPath);
                int x = (index % AtlasColumns) * AtlasIconSize;
                int y = (index / AtlasColumns) * AtlasIconSize;
                icon = _atlas.CropRegion(x, y, AtlasIconSize, AtlasIconSize);
                Icons.Add(key, icon);
            }

            return icon;
        }

        public static BitmapIcon GetFileIcon(string path, bool isDirectory, bool isDisk = false)
        {
            if (isDisk)
                return GetIcon("disk");
            if (isDirectory)
                return GetIcon("folder");

            string extension = Path.GetExtension(path ?? "").ToLowerInvariant();
            return extension switch
            {
                ".bmp" or ".gif" or ".jpeg" or ".jpg" or ".png" => GetIcon("imagefile"),
                ".csv" or ".xls" or ".xlsx" => GetIcon("spreadsheet"),
                ".md" or ".log" or ".txt" => GetIcon("notepad"),
                _ => GetIcon("file")
            };
        }
    }
}
