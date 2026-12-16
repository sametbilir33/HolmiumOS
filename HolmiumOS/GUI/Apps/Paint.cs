using System.Drawing;
using System.Text;
using Cosmos.Kernel.System.Graphics;
using HolmiumOS.GUI.Controls;
using HolmiumOS.System;

namespace HolmiumOS.GUI.Apps
{
    public class Paint : AppBase
    {
        private PaintSurface? _surface;
        private ColorPicker? _colorPicker;
        private Label? _statusLabel;
        private Label? _brushSizeLabel;

        public Paint() : base("Paint")
        {
        }

        public override void Load()
        {
            if (Window == null)
                return;

            Window.Title = "Paint";

            var colorPicker = new ColorPicker(12, 12, 166);
            _colorPicker = colorPicker;
            var brushLabel = new Label("Kalem:", 188, 20);
            var brushSlider = new Slider(238, 14, 142)
            {
                Minimum = 0,
                Maximum = 100,
                Value = 20
            };

            var surface = new PaintSurface(12, 78, 620, 340, IsColorPickerBlockingPaint);
            _surface = surface;
            surface.BrushColor = colorPicker.SelectedColor;
            surface.BrushSize = 1 + brushSlider.Value / 5;

            var brushSizeLabel = new Label($"{surface.BrushSize} px", 388, 20);
            var statusLabel = new Label("Hazir", 12, 52);
            _brushSizeLabel = brushSizeLabel;
            _statusLabel = statusLabel;

            colorPicker.ToolTipText = "Firca rengini sec";
            colorPicker.OnColorChanged = color =>
            {
                if (_surface != null)
                    _surface.BrushColor = color;
            };

            brushSlider.ToolTipText = "Firca kalinligini ayarla";
            brushSlider.OnValueChanged = value =>
            {
                if (_surface == null)
                    return;

                _surface.BrushSize = 1 + value / 5;
                if (_brushSizeLabel != null)
                    _brushSizeLabel.Text = $"{_surface.BrushSize} px";
                Init.MarkSceneDirty();
            };

            var clearButton = new Button("Temizle", 452, 12, 84, 34)
            {
                ClickAction = () =>
                {
                    _surface?.ClearSurface();
                    SetStatus("Tuval temizlendi");
                }
            };

            var saveButton = new Button("PNG Kaydet", 544, 12, 92, 34)
            {
                ClickAction = SaveAs
            };

            Window.AddControl(colorPicker);
            Window.AddControl(brushLabel);
            Window.AddControl(brushSlider);
            Window.AddControl(brushSizeLabel);
            Window.AddControl(clearButton);
            Window.AddControl(saveButton);
            Window.AddControl(statusLabel);
            Window.AddControl(surface);

            Window.UpdateSize();
            Init.MarkSceneDirty();
        }

        private void SaveAs()
        {
            string home = UserManager.IsLoggedIn ? UserManager.HomeDirectory : "/home";
            if (string.IsNullOrWhiteSpace(home))
                home = "/home";

            var dialog = new MessageBox(
                title: "PNG Kaydet",
                message: "Dosya yolunu girin:",
                showInput: true,
                defaultInput: $"{home}/paint.png",
                onConfirm: SavePng,
                confirmBtnText: "Kaydet");
            AppManager.Run(dialog);
            Init.MarkSceneDirty();
        }

        private void SavePng(string path)
        {
            if (_surface == null || string.IsNullOrWhiteSpace(path))
            {
                SetStatus("Gecerli bir dosya yolu girin");
                return;
            }

            try
            {
                string resolvedPath = FileSystemManager.ResolvePath(path.Trim());
                if (!resolvedPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    resolvedPath += ".png";

                if (!PermissionManager.CanWrite(resolvedPath))
                {
                    SetStatus("Yetki isteniyor...");
                    Polkit.RequestAuthorization(
                        PermissionManager.GetRequiredWriteAction(resolvedPath),
                        "Korumali konuma PNG kaydetmek icin.",
                        granted =>
                        {
                            if (!AppManager.apps.Contains(this))
                                return;
                            if (granted)
                                SavePng(resolvedPath);
                            else
                                SetStatus("Kaydetme yetkisi reddedildi.");
                        });
                    return;
                }

                FileSystemManager.WriteBytes(resolvedPath, _surface.EncodePng());
                SetStatus("Kaydedildi: " + resolvedPath);
            }
            catch (Exception ex)
            {
                SetStatus("PNG kaydedilemedi: " + ex.Message);
                SendNotification("Paint", "PNG dosyasi kaydedilemedi: " + ex.Message, NotificationType.Error);
            }
        }

        private void SetStatus(string text)
        {
            if (_statusLabel != null)
                _statusLabel.Text = text;
            Init.MarkSceneDirty();
        }

        private bool IsColorPickerBlockingPaint(int mouseX, int mouseY)
        {
            if (Window == null || _colorPicker == null || !_colorPicker.IsOpen)
                return false;

            int originalX = _colorPicker.X;
            int originalY = _colorPicker.Y;
            _colorPicker.X = Window.X + originalX;
            _colorPicker.Y = Window.Y + Window.TitleBarHeight + Window.ContentTop + originalY;
            bool contains = _colorPicker.Contains(mouseX, mouseY);
            _colorPicker.X = originalX;
            _colorPicker.Y = originalY;
            return contains;
        }

        private sealed class PaintSurface : Control
        {
            private const byte ZlibHeaderCompressionMethod = 0x78;
            private const byte ZlibHeaderNoCompression = 0x01;
            private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };

            private Canvas _bitmap;
            private Color[] _pixels;
            private int _bitmapWidth;
            private int _bitmapHeight;
            private bool _wasLeftDown;
            private bool _drawing;
            private bool _lastPointInside;
            private int _lastPointX;
            private int _lastPointY;
            private readonly Func<int, int, bool> _inputBlockedAt;

            public Color BrushColor { get; set; } = Color.Black;
            public int BrushSize { get; set; } = 5;

            public PaintSurface(int x, int y, int width, int height, Func<int, int, bool> inputBlockedAt)
                : base(x, y, width, height)
            {
                _inputBlockedAt = inputBlockedAt;
                _bitmapWidth = Math.Max(1, width);
                _bitmapHeight = Math.Max(1, height);
                _pixels = new Color[_bitmapWidth * _bitmapHeight];
                Array.Fill(_pixels, Color.White);
                _bitmap = new Canvas(_bitmapWidth, _bitmapHeight);
                _bitmap.Clear(Color.White);
            }

            public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
            {
                EnsureBitmapSize();
                bool blocked = _inputBlockedAt(mouseX, mouseY);
                base.UpdateInput(mouseX, mouseY, leftDown && !blocked);

                bool justPressed = leftDown && !_wasLeftDown;
                _wasLeftDown = leftDown;
                if (!leftDown)
                {
                    _drawing = false;
                    _lastPointInside = false;
                    return;
                }

                if (blocked)
                {
                    _drawing = false;
                    _lastPointInside = false;
                    return;
                }

                if (justPressed && IsInside(mouseX, mouseY))
                {
                    Focused = true;
                    _drawing = true;
                    _lastPointInside = false;
                }

                if (!_drawing)
                    return;

                if (!IsInside(mouseX, mouseY))
                {
                    _lastPointInside = false;
                    return;
                }

                int pointX = mouseX - X;
                int pointY = mouseY - Y;
                if (_lastPointInside)
                    DrawSegment(_lastPointX, _lastPointY, pointX, pointY);
                else
                    Stamp(pointX, pointY);

                _lastPointX = pointX;
                _lastPointY = pointY;
                _lastPointInside = true;
                Invalidate();
            }

            public override void Draw(Canvas canvas)
            {
                if (!Visible || canvas == null || Width <= 0 || Height <= 0)
                    return;

                EnsureBitmapSize();
                canvas.DrawCanvas(_bitmap, X, Y);
                ControlVisuals.DrawRoundedOutlineAA(canvas, ControlVisuals.Border,
                    X - 1, Y - 1, Width + 2, Height + 2, 5f);
            }

            public override void Click()
            {
                Focused = true;
            }

            public void ClearSurface()
            {
                Array.Fill(_pixels, Color.White);
                _bitmap.Clear(Color.White);
                Invalidate();
                Init.MarkSceneDirty();
            }

            public byte[] EncodePng()
            {
                EnsureBitmapSize();
                byte[] scanlines = new byte[_bitmapHeight * (_bitmapWidth * 4 + 1)];
                int offset = 0;

                for (int y = 0; y < _bitmapHeight; y++)
                {
                    scanlines[offset++] = 0;
                    for (int x = 0; x < _bitmapWidth; x++)
                    {
                        Color pixel = _pixels[y * _bitmapWidth + x];
                        scanlines[offset++] = pixel.R;
                        scanlines[offset++] = pixel.G;
                        scanlines[offset++] = pixel.B;
                        scanlines[offset++] = pixel.A;
                    }
                }

                byte[] compressed = CreateUncompressedZlibStream(scanlines);
                using var png = new MemoryStream();
                png.Write(PngSignature, 0, PngSignature.Length);

                byte[] header = new byte[13];
                WriteBigEndian(header, 0, (uint)_bitmapWidth);
                WriteBigEndian(header, 4, (uint)_bitmapHeight);
                header[8] = 8;
                header[9] = 6;
                WriteChunk(png, "IHDR", header);
                WriteChunk(png, "IDAT", compressed);
                WriteChunk(png, "IEND", Array.Empty<byte>());

                return png.ToArray();
            }

            private bool IsInside(int mouseX, int mouseY)
            {
                return mouseX >= X && mouseX < X + Width &&
                       mouseY >= Y && mouseY < Y + Height;
            }

            private void EnsureBitmapSize()
            {
                int width = Math.Max(1, Width);
                int height = Math.Max(1, Height);
                if (width == _bitmapWidth && height == _bitmapHeight)
                    return;

                var resizedPixels = new Color[width * height];
                Array.Fill(resizedPixels, Color.White);
                int copyWidth = Math.Min(width, _bitmapWidth);
                int copyHeight = Math.Min(height, _bitmapHeight);
                for (int y = 0; y < copyHeight; y++)
                {
                    Array.Copy(_pixels, y * _bitmapWidth, resizedPixels, y * width, copyWidth);
                }

                var resizedBitmap = new Canvas(width, height);
                resizedBitmap.Clear(Color.White);
                resizedBitmap.DrawCanvas(_bitmap, 0, 0);

                _pixels = resizedPixels;
                _bitmap = resizedBitmap;
                _bitmapWidth = width;
                _bitmapHeight = height;
                Invalidate();
                Init.MarkSceneDirty();
            }

            private void Stamp(int centerX, int centerY)
            {
                int radius = Math.Max(0, BrushSize / 2);
                int radiusSquared = radius * radius;
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        if (x * x + y * y > radiusSquared)
                            continue;

                        int px = centerX + x;
                        int py = centerY + y;
                        if (px < 0 || px >= _bitmapWidth || py < 0 || py >= _bitmapHeight)
                            continue;

                        _pixels[py * _bitmapWidth + px] = BrushColor;
                        _bitmap.DrawPoint(BrushColor, px, py);
                    }
                }
            }

            private void DrawSegment(int startX, int startY, int endX, int endY)
            {
                int distanceX = endX - startX;
                int distanceY = endY - startY;
                int steps = Math.Max(Math.Abs(distanceX), Math.Abs(distanceY));
                if (steps == 0)
                {
                    Stamp(endX, endY);
                    return;
                }

                for (int step = 1; step <= steps; step++)
                {
                    int x = startX + distanceX * step / steps;
                    int y = startY + distanceY * step / steps;
                    Stamp(x, y);
                }
            }

            private static byte[] CreateUncompressedZlibStream(byte[] data)
            {
                using var zlib = new MemoryStream();
                zlib.WriteByte(ZlibHeaderCompressionMethod);
                zlib.WriteByte(ZlibHeaderNoCompression);

                int offset = 0;
                while (offset < data.Length)
                {
                    int blockLength = Math.Min(65535, data.Length - offset);
                    bool finalBlock = offset + blockLength == data.Length;
                    ushort length = (ushort)blockLength;
                    ushort inverseLength = unchecked((ushort)~length);

                    zlib.WriteByte(finalBlock ? (byte)1 : (byte)0);
                    zlib.WriteByte((byte)length);
                    zlib.WriteByte((byte)(length >> 8));
                    zlib.WriteByte((byte)inverseLength);
                    zlib.WriteByte((byte)(inverseLength >> 8));
                    zlib.Write(data, offset, blockLength);
                    offset += blockLength;
                }

                uint adlerA = 1;
                uint adlerB = 0;
                for (int i = 0; i < data.Length; i++)
                {
                    adlerA = (adlerA + data[i]) % 65521;
                    adlerB = (adlerB + adlerA) % 65521;
                }

                WriteBigEndian(zlib, (adlerB << 16) | adlerA);
                return zlib.ToArray();
            }

            private static void WriteChunk(Stream stream, string name, byte[] data)
            {
                byte[] type = Encoding.ASCII.GetBytes(name);
                WriteBigEndian(stream, (uint)data.Length);
                stream.Write(type, 0, type.Length);
                stream.Write(data, 0, data.Length);

                uint crc = 0xffffffff;
                for (int i = 0; i < type.Length; i++)
                    crc = UpdateCrc(crc, type[i]);
                for (int i = 0; i < data.Length; i++)
                    crc = UpdateCrc(crc, data[i]);
                WriteBigEndian(stream, ~crc);
            }

            private static uint UpdateCrc(uint crc, byte value)
            {
                crc ^= value;
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320 : crc >> 1;
                return crc;
            }

            private static void WriteBigEndian(byte[] buffer, int offset, uint value)
            {
                buffer[offset] = (byte)(value >> 24);
                buffer[offset + 1] = (byte)(value >> 16);
                buffer[offset + 2] = (byte)(value >> 8);
                buffer[offset + 3] = (byte)value;
            }

            private static void WriteBigEndian(Stream stream, uint value)
            {
                stream.WriteByte((byte)(value >> 24));
                stream.WriteByte((byte)(value >> 16));
                stream.WriteByte((byte)(value >> 8));
                stream.WriteByte((byte)value);
            }
        }
    }
}
