using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using HolmiumOS.Messaging.Logging;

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
            int width = png.Width;
            int height = png.Height;
            int[]? rawData = png.RawData;

            if (width <= 0 || width > 1024 || height <= 0 || height > 1024 || rawData == null || rawData.Length < width * height)
                throw new InvalidDataException("Invalid or unsupported PNG icon: " + path);

            var pixels = new Color[width * height];

            for (int i = 0; i < pixels.Length; i++)
            {
                int argb = rawData[i];
                pixels[i] = Color.FromArgb((argb >> 24) & 0xFF, (argb >> 16) & 0xFF, (argb >> 8) & 0xFF, argb & 0xFF);
            }

            return new BitmapIcon(width, height, pixels);
        }

        internal BitmapIcon CropRegion(int x, int y, int width, int height)
        {
            if (x < 0 || y < 0 || width <= 0 || height <= 0 || width > Width || height > Height || x > Width - width || y > Height - height)
                throw new ArgumentOutOfRangeException(nameof(x), "Icon region is outside the atlas.");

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
                    int sourceY = py * Height / size;
                    int sourceRow = sourceY * Width;

                    for (int px = 0; px < size; px++)
                    {
                        int sourceX = px * Width / size;
                        scaled.DrawPoint(_pixels[sourceRow + sourceX], px, py);
                    }
                }

                _scaledCanvases[size] = scaled;
            }

            canvas.DrawCanvas(scaled, x, y);
        }
    }

    public static class AppIconLibrary
    {
        private static string IconAtlasPath => Init.ResourcePath("Resources/Icons/icon-atlas.png");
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
            ["Paint"] = "application",
            ["Showcase"] = "showcase",
            ["DesktopBackground"] = "wallpaper",
            ["ImageViewer"] = "imageviewer",
            ["CalendarApp"] = "calendar",
            ["Spreadsheet"] = "spreadsheet",
            ["NumberGuess"] = "numberguess",
            ["Installer"] = "application",
            ["PolkitAgent"] = "application",
            ["LogViewer"] = "application",
            ["Terminal"] = "terminal",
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
            ["application"] = 22,
            ["terminal"] = 23,
        };

        private static readonly Dictionary<string, BitmapIcon> Icons = new Dictionary<string, BitmapIcon>();
        private static BitmapIcon? _atlas;

        public static BitmapIcon GetAppIcon(string appTypeName)
        {
            if (!AppIcons.TryGetValue(appTypeName, out string? key))
            {
                LogManager.Warning("AppIconLibrary", "No app icon mapping for " + appTypeName + "; using generic icon.");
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

                int x = index % AtlasColumns * AtlasIconSize;
                int y = index / AtlasColumns * AtlasIconSize;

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