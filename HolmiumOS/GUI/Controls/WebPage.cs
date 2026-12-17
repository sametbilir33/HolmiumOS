using System;
using System.Collections.Generic;
using System.Drawing;
using HolmiumOS.Network.Web;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class WebPage : Control
    {
        private sealed class LinkArea
        {
            public string Url = "";
            public int X;
            public int Y;
            public int Width;
            public int Height;
        }

        private readonly List<LinkArea> _links = new List<LinkArea>();
        private int _scrollY;
        private int _maxScrollY;
        private int _thumbH = 24;
        private int _thumbY;
        private bool _draggingScrollbar;
        private int _dragOffsetY;
        private const int ScrollbarWidth = 10;

        public HtmlPageDocument? Document { get; set; }
        public string Message { get; set; } = "Sayfa bekleniyor...";
        public Action<string>? LinkClicked { get; set; }

        private const int Padding = 14;
        private static readonly Color PageBackground = Color.White;
        private static readonly Color DefaultText = Color.FromArgb(35, 35, 35);

        public WebPage(int x, int y, int width, int height) : base(x, y, width, height)
        {
        }

        public void SetDocument(HtmlPageDocument document)
        {
            Document = document;
            Message = "";
            _scrollY = 0;
            _maxScrollY = 0;
            _links.Clear();
            Invalidate();
        }

        public void ShowMessage(string message)
        {
            Document = null;
            Message = message ?? "";
            _scrollY = 0;
            _maxScrollY = 0;
            _links.Clear();
            Invalidate();
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0)
                return;

            Color pageBg = ParseColor(Document?.BackgroundColor, PageBackground);
            canvas.DrawFilledRectangle(pageBg, X, Y, Width, Height);
            _links.Clear();

            if (Document == null)
            {
                ControlVisuals.TextAt(canvas, Message, DefaultText, X + Padding, Y + Padding);
                return;
            }

            int viewportLeft = X + Padding;
            int viewportRight = X + Width - Padding - ScrollbarWidth;
            int viewportWidth = Math.Max(1, viewportRight - viewportLeft);
            int startY = Y + Padding - _scrollY;
            int cursorY = startY;

            foreach (HtmlPageBlock block in Document.Blocks)
            {
                int fontSize = GetFontSize(block.Style, 14);
                int blockLineHeight = ControlVisuals.TextHeight(fontSize) + 3;

                int defaultMarginTop = block.Tag.StartsWith("h") ? 10 : block.Tag == "p" ? 7 : 2;
                int defaultMarginBottom = block.Tag.StartsWith("h") ? 8 : block.Tag == "p" ? 8 : 3;
                int marginTop = GetPx(block.Style, "margin-top", defaultMarginTop);
                int marginBottom = GetPx(block.Style, "margin-bottom", defaultMarginBottom);
                int padTop = GetPx(block.Style, "padding-top", 0);
                int padBottom = GetPx(block.Style, "padding-bottom", 0);
                int padLeft = GetPx(block.Style, "padding-left", 0);
                int padRight = GetPx(block.Style, "padding-right", 0);

                int maxW = GetPx(block.Style, "max-width", viewportWidth);
                int blockWidth = Math.Min(viewportWidth, maxW);
                bool centerBox = IsAuto(block.Style, "margin-left") && IsAuto(block.Style, "margin-right");
                int marginLeft = centerBox ? (viewportWidth - blockWidth) / 2 : GetPx(block.Style, "margin-left", 0);

                int boxLeft = viewportLeft + Math.Max(0, marginLeft);
                blockWidth = Math.Min(blockWidth, Math.Max(1, viewportRight - boxLeft));
                int contentLeft = boxLeft + padLeft;
                int contentRight = Math.Min(viewportRight, boxLeft + blockWidth - padRight);
                int contentWidth = Math.Max(1, contentRight - contentLeft);

                cursorY += marginTop;

                int borderTopW = GetPx(block.Style, "border-top-width", 0);
                if (borderTopW > 0 && cursorY >= Y && cursorY < Y + Height)
                {
                    Color borderTopColor = GetColor(block.Style, "border-top-color", DefaultText);
                    if (borderTopColor.A > 0)
                        canvas.DrawFilledRectangle(borderTopColor, boxLeft, cursorY, blockWidth, Math.Min(borderTopW, 4));
                }

                cursorY += padTop;

                Color blockBackground = GetColor(block.Style, "background-color", Color.Transparent);
                string textAlign = block.Style.TryGetValue("text-align", out string? ta) ? ta.Trim().ToLowerInvariant() : "left";

                // Satırları önceden sararak text-align (center/right/left) ve yükseklik hesabını doğru yap
                var lines = new List<(List<(string Ch, int W, int H, int FontSize, Color TextColor, Color BgColor, bool Underline, string? Href, byte[]? ImageBytes)> Glyphs, int LineWidth, int LineHeight)>();
                var currentLine = new List<(string Ch, int W, int H, int FontSize, Color TextColor, Color BgColor, bool Underline, string? Href, byte[]? ImageBytes)>();
                int currentLineW = 0;
                int currentLineH = blockLineHeight;

                bool isFlex = block.Style.TryGetValue("display", out string? disp) && disp.Trim().Equals("flex", StringComparison.OrdinalIgnoreCase);
                int flexGap = isFlex ? GetPx(block.Style, "gap", 0) : 0;
                HtmlPageRun? prevRun = null;

                foreach (HtmlPageRun run in block.Runs)
                {
                    if (flexGap > 0 && prevRun != null && prevRun.Href != run.Href && !string.IsNullOrWhiteSpace(run.Text))
                    {
                        currentLine.Add((" ", flexGap, blockLineHeight, fontSize, DefaultText, Color.Transparent, false, null, null));
                        currentLineW += flexGap;
                    }
                    prevRun = run;

                    int runFontSize = GetFontSize(run.Style, fontSize);
                    int runHeight = ControlVisuals.TextHeight(runFontSize);
                    Color textColor = GetColor(run.Style, "color", DefaultText);
                    Color runBackground = GetColor(run.Style, "background-color", blockBackground);
                    bool underline = run.Style.TryGetValue("text-decoration", out string? decoration) && decoration.Contains("underline");

                    if (run.ImageBytes != null)
                    {
                        int imgW = run.ImageWidth > 0 ? run.ImageWidth : 90;
                        int imgH = run.ImageHeight > 0 ? run.ImageHeight : 20;
                        if (currentLineW + imgW > contentWidth && currentLineW > 0)
                        {
                            lines.Add((currentLine, currentLineW, currentLineH));
                            currentLine = new List<(string, int, int, int, Color, Color, bool, string?, byte[]?)>();
                            currentLineW = 0;
                            currentLineH = blockLineHeight;
                        }
                        currentLine.Add(("", imgW, imgH, runFontSize, textColor, runBackground, false, run.Href, run.ImageBytes));
                        currentLineW += imgW + 6;
                        currentLineH = Math.Max(currentLineH, imgH + 4);
                        continue;
                    }

                    foreach (char character in run.Text)
                    {
                        if (character == '\r')
                            continue;

                        if (character == '\n')
                        {
                            lines.Add((currentLine, currentLineW, currentLineH));
                            currentLine = new List<(string, int, int, int, Color, Color, bool, string?, byte[]?)>();
                            currentLineW = 0;
                            currentLineH = blockLineHeight;
                            continue;
                        }

                        string charText = character.ToString();
                        int charWidth = ControlVisuals.TextWidth(charText, runFontSize);

                        if (currentLineW + charWidth > contentWidth && currentLineW > 0)
                        {
                            lines.Add((currentLine, currentLineW, currentLineH));
                            currentLine = new List<(string, int, int, int, Color, Color, bool, string?, byte[]?)>();
                            currentLineW = 0;
                            currentLineH = blockLineHeight;
                        }

                        currentLine.Add((charText, charWidth, runHeight, runFontSize, textColor, runBackground, underline, run.Href, null));
                        currentLineW += charWidth;
                        currentLineH = Math.Max(currentLineH, runHeight + 3);
                    }
                }

                if (currentLine.Count > 0)
                    lines.Add((currentLine, currentLineW, currentLineH));

                int blockStartY = cursorY;
                int totalLinesHeight = 0;
                foreach (var line in lines)
                    totalLinesHeight += line.LineHeight;

                if (blockBackground.A > 0 && totalLinesHeight > 0 && cursorY + totalLinesHeight > Y && cursorY < Y + Height)
                {
                    int bgTop = Math.Max(Y, cursorY);
                    int bgBottom = Math.Min(Y + Height, cursorY + totalLinesHeight);
                    if (bgBottom > bgTop)
                        canvas.DrawFilledRectangle(blockBackground, boxLeft, bgTop, blockWidth, bgBottom - bgTop);
                }

                int borderLeftW = GetPx(block.Style, "border-left-width", 0);
                if (borderLeftW > 0 && totalLinesHeight > 0 && cursorY + totalLinesHeight > Y && cursorY < Y + Height)
                {
                    Color borderLeftColor = GetColor(block.Style, "border-left-color", DefaultText);
                    int bTop = Math.Max(Y, cursorY);
                    int bBottom = Math.Min(Y + Height, cursorY + totalLinesHeight);
                    if (borderLeftColor.A > 0 && bBottom > bTop)
                        canvas.DrawFilledRectangle(borderLeftColor, boxLeft, bTop, Math.Min(borderLeftW, 4), bBottom - bTop);
                }

                foreach (var line in lines)
                {
                    int drawX = contentLeft;
                    if (textAlign == "center")
                        drawX = contentLeft + Math.Max(0, (contentWidth - line.LineWidth) / 2);
                    else if (textAlign == "right")
                        drawX = contentLeft + Math.Max(0, contentWidth - line.LineWidth);

                    if (cursorY + line.LineHeight > Y && cursorY < Y + Height)
                    {
                        foreach (var g in line.Glyphs)
                        {
                            if (drawX + g.W <= viewportRight && cursorY >= Y && cursorY + g.H <= Y + Height)
                            {
                                if (g.ImageBytes != null)
                                {
                                    try
                                    {
                                        var png = new Png(g.ImageBytes);
                                        var picBox = new PictureBox(drawX, cursorY, g.W, g.H, png)
                                        {
                                            SizeMode = PictureBoxSizeMode.Zoom
                                        };
                                        picBox.Draw(canvas);
                                    }
                                    catch
                                    {
                                    }
                                }
                                else
                                {
                                    if (g.BgColor.A > 0)
                                        canvas.DrawFilledRectangle(g.BgColor, drawX, cursorY, g.W, g.H);

                                    ControlVisuals.TextAt(canvas, g.Ch, g.TextColor, drawX, cursorY, g.FontSize);

                                    if (g.Underline)
                                        canvas.DrawLine(g.TextColor, drawX, cursorY + g.H - 1, drawX + g.W, cursorY + g.H - 1);
                                }

                                if (!string.IsNullOrEmpty(g.Href))
                                    _links.Add(new LinkArea { Url = g.Href, X = drawX, Y = cursorY, Width = g.W, Height = g.H });
                            }

                            drawX += g.W;
                        }
                    }

                    cursorY += line.LineHeight;
                }

                cursorY += padBottom + marginBottom;

                int borderBottomW = GetPx(block.Style, "border-bottom-width", 0);
                if (borderBottomW > 0 && cursorY >= Y && cursorY < Y + Height)
                {
                    Color borderBottomColor = GetColor(block.Style, "border-bottom-color", DefaultText);
                    if (borderBottomColor.A > 0)
                        canvas.DrawFilledRectangle(borderBottomColor, boxLeft, cursorY - padBottom - marginBottom, blockWidth, Math.Min(borderBottomW, 6));
                }
            }

            int totalContentHeight = (cursorY - startY) + Padding * 2;
            _maxScrollY = Math.Max(0, totalContentHeight - Height);
            if (_scrollY > _maxScrollY)
                _scrollY = _maxScrollY;

            // Sağda kaydırma çubuğu
            int sbX = X + Width - ScrollbarWidth;
            canvas.DrawFilledRectangle(Color.FromArgb(40, 42, 48), sbX, Y, ScrollbarWidth, Height);
            if (_maxScrollY > 0)
            {
                _thumbH = Math.Max(24, (int)((long)Height * Height / Math.Max(Height + 1, totalContentHeight)));
                int trackRange = Math.Max(1, Height - _thumbH);
                _thumbY = Y + (int)((long)_scrollY * trackRange / _maxScrollY);
                canvas.DrawFilledRectangle(Color.FromArgb(130, 140, 155), sbX + 2, _thumbY, ScrollbarWidth - 4, _thumbH);
            }
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            base.UpdateInput(mouseX, mouseY, leftDown);

            if (!leftDown)
            {
                _draggingScrollbar = false;
                return;
            }

            if (_maxScrollY <= 0)
                return;

            if (!_draggingScrollbar)
            {
                if (mouseX >= X + Width - ScrollbarWidth && mouseX <= X + Width && mouseY >= Y && mouseY <= Y + Height)
                {
                    _draggingScrollbar = true;
                    _dragOffsetY = (mouseY >= _thumbY && mouseY <= _thumbY + _thumbH)
                        ? (mouseY - _thumbY)
                        : (_thumbH / 2);
                }
            }

            if (_draggingScrollbar)
            {
                int trackRange = Math.Max(1, Height - _thumbH);
                int newThumbY = Math.Clamp(mouseY - _dragOffsetY, Y, Y + trackRange);
                int newScrollY = (int)((long)(newThumbY - Y) * _maxScrollY / trackRange);
                if (newScrollY != _scrollY)
                {
                    _scrollY = newScrollY;
                    Invalidate();
                }
            }
        }

        public override void ClickAt(int mouseX, int mouseY)
        {
            if (mouseX >= X + Width - ScrollbarWidth && mouseX <= X + Width && _maxScrollY > 0)
            {
                int relY = Math.Clamp(mouseY - Y, 0, Math.Max(1, Height));
                _scrollY = (int)((long)relY * _maxScrollY / Math.Max(1, Height));
                Invalidate();
                return;
            }

            for (int i = _links.Count - 1; i >= 0; i--)
            {
                LinkArea link = _links[i];
                if (mouseX >= link.X && mouseX <= link.X + link.Width && mouseY >= link.Y && mouseY <= link.Y + link.Height)
                {
                    LinkClicked?.Invoke(link.Url);
                    return;
                }
            }
        }

        public override void Click()
        {
        }

        private static int GetPx(Dictionary<string, string> style, string property, int fallback)
        {
            if (!style.TryGetValue(property, out string? value) || string.IsNullOrWhiteSpace(value))
                return fallback;

            string cleaned = value.Trim().ToLowerInvariant();
            if (cleaned == "auto" || cleaned == "none")
                return fallback;

            double mult = 1.0;
            if (cleaned.EndsWith("rem") || cleaned.EndsWith("em"))
            {
                mult = 16.0;
                cleaned = cleaned.EndsWith("rem") ? cleaned.Substring(0, cleaned.Length - 3) : cleaned.Substring(0, cleaned.Length - 2);
            }
            else
            {
                cleaned = cleaned.Replace("px", "");
            }

            if (double.TryParse(cleaned, global::System.Globalization.NumberStyles.Float, global::System.Globalization.CultureInfo.InvariantCulture, out double px))
                return Math.Max(0, (int)Math.Round(px * mult));

            return fallback;
        }

        private static bool IsAuto(Dictionary<string, string> style, string property)
        {
            return style.TryGetValue(property, out string? value) && value.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase);
        }

        private static int GetFontSize(Dictionary<string, string> style, int defaultSize)
        {
            if (!style.TryGetValue("font-size", out string? value))
                return defaultSize;

            value = value.Trim().ToLowerInvariant();
            double mult = 1.0;
            if (value.EndsWith("rem") || value.EndsWith("em"))
            {
                mult = 16.0;
                value = value.EndsWith("rem") ? value.Substring(0, value.Length - 3) : value.Substring(0, value.Length - 2);
            }
            else
            {
                value = value.Replace("px", "").Replace("pt", "");
            }

            if (!double.TryParse(value, global::System.Globalization.NumberStyles.Float, global::System.Globalization.CultureInfo.InvariantCulture, out double size))
                return defaultSize;

            return Math.Clamp((int)Math.Round(size * mult), 8, 36);
        }

        private static Color GetColor(Dictionary<string, string> style, string property, Color fallback)
        {
            if (!style.TryGetValue(property, out string? value))
                return fallback;

            return ParseColor(value, fallback);
        }

        private static Color ParseColor(string? value, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
                return fallback;

            value = value.Trim().ToLowerInvariant();
            if (value == "transparent")
                return Color.Transparent;

            try
            {
                if (value.StartsWith("#"))
                {
                    string hex = value.Substring(1);
                    if (hex.Length == 3)
                        return Color.FromArgb(255, Convert.ToInt32(hex.Substring(0, 1) + hex.Substring(0, 1), 16), Convert.ToInt32(hex.Substring(1, 1) + hex.Substring(1, 1), 16), Convert.ToInt32(hex.Substring(2, 1) + hex.Substring(2, 1), 16));

                    if (hex.Length == 4)
                        return Color.FromArgb(Convert.ToInt32(hex.Substring(3, 1) + hex.Substring(3, 1), 16), Convert.ToInt32(hex.Substring(0, 1) + hex.Substring(0, 1), 16), Convert.ToInt32(hex.Substring(1, 1) + hex.Substring(1, 1), 16), Convert.ToInt32(hex.Substring(2, 1) + hex.Substring(2, 1), 16));

                    if (hex.Length == 6)
                        return Color.FromArgb(255, Convert.ToInt32(hex.Substring(0, 2), 16), Convert.ToInt32(hex.Substring(2, 2), 16), Convert.ToInt32(hex.Substring(4, 2), 16));

                    if (hex.Length == 8)
                        return Color.FromArgb(Convert.ToInt32(hex.Substring(6, 2), 16), Convert.ToInt32(hex.Substring(0, 2), 16), Convert.ToInt32(hex.Substring(2, 2), 16), Convert.ToInt32(hex.Substring(4, 2), 16));
                }

                if (value.StartsWith("rgb(") || value.StartsWith("rgba("))
                {
                    int open = value.IndexOf('(');
                    int close = value.LastIndexOf(')');
                    if (open >= 0 && close > open)
                    {
                        string[] parts = value.Substring(open + 1, close - open - 1).Split(',');
                        if (parts.Length >= 3)
                        {
                            int r = Math.Clamp((int)Math.Round(double.Parse(parts[0].Trim(), global::System.Globalization.CultureInfo.InvariantCulture)), 0, 255);
                            int g = Math.Clamp((int)Math.Round(double.Parse(parts[1].Trim(), global::System.Globalization.CultureInfo.InvariantCulture)), 0, 255);
                            int b = Math.Clamp((int)Math.Round(double.Parse(parts[2].Trim(), global::System.Globalization.CultureInfo.InvariantCulture)), 0, 255);
                            int a = 255;
                            if (parts.Length >= 4 && double.TryParse(parts[3].Trim(), global::System.Globalization.NumberStyles.Float, global::System.Globalization.CultureInfo.InvariantCulture, out double alpha))
                                a = Math.Clamp((int)Math.Round(alpha <= 1.0 ? alpha * 255.0 : alpha), 0, 255);
                            return Color.FromArgb(a, r, g, b);
                        }
                    }
                }

                if (value.StartsWith("hsl(") || value.StartsWith("hsla("))
                {
                    int open = value.IndexOf('(');
                    int close = value.LastIndexOf(')');
                    if (open >= 0 && close > open)
                    {
                        string[] parts = value.Substring(open + 1, close - open - 1).Split(',');
                        if (parts.Length >= 3)
                        {
                            double h = double.Parse(parts[0].Trim().Replace("deg", ""), global::System.Globalization.CultureInfo.InvariantCulture) % 360.0;
                            if (h < 0) h += 360.0;
                            double s = Math.Clamp(double.Parse(parts[1].Trim().TrimEnd('%'), global::System.Globalization.CultureInfo.InvariantCulture) / 100.0, 0.0, 1.0);
                            double l = Math.Clamp(double.Parse(parts[2].Trim().TrimEnd('%'), global::System.Globalization.CultureInfo.InvariantCulture) / 100.0, 0.0, 1.0);
                            int a = 255;
                            if (parts.Length >= 4 && double.TryParse(parts[3].Trim(), global::System.Globalization.NumberStyles.Float, global::System.Globalization.CultureInfo.InvariantCulture, out double alpha))
                                a = Math.Clamp((int)Math.Round(alpha <= 1.0 ? alpha * 255.0 : alpha), 0, 255);

                            double c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
                            double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
                            double m = l - c / 2.0;
                            double r1 = 0, g1 = 0, b1 = 0;
                            if (h < 60) { r1 = c; g1 = x; }
                            else if (h < 120) { r1 = x; g1 = c; }
                            else if (h < 180) { g1 = c; b1 = x; }
                            else if (h < 240) { g1 = x; b1 = c; }
                            else if (h < 300) { r1 = x; b1 = c; }
                            else { r1 = c; b1 = x; }

                            return Color.FromArgb(a,
                                Math.Clamp((int)Math.Round((r1 + m) * 255.0), 0, 255),
                                Math.Clamp((int)Math.Round((g1 + m) * 255.0), 0, 255),
                                Math.Clamp((int)Math.Round((b1 + m) * 255.0), 0, 255));
                        }
                    }
                }

                Color named = Color.FromName(value);
                return named.IsKnownColor ? named : fallback;
            }
            catch
            {
                return fallback;
            }
        }
    }
}