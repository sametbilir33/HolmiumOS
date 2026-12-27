using System.Text;
using Cosmos.Kernel.System.Input;
using HolmiumOS.GUI.Controls;
using HolmiumOS.Network.HTTP;
using HolmiumOS.Network.Web;

namespace HolmiumOS.GUI.Apps
{
    public class Browser : AppBase
    {
        private TextBox? _addressBar;
        private readonly string _startUrl;
        private WebPage? _pageContent;
        private Label? _statusLabel;
        private Button? _backButton;
        private Button? _forwardButton;
        private Button? _reloadButton;

        private readonly List<string> _history = new List<string>();
        private int _historyIndex = -1;

        private readonly object _resultLock = new object();
        private Thread? _workerThread;
        private HtmlPageDocument? _pendingDocument;
        private string? _pendingStatus;
        private string? _pendingUrl;
        private string? _pendingError;
        private bool _pendingResult;
        private volatile bool _loading;
        private volatile bool _closing;
        private int _navigationMode;
        private int _navigationTarget;

        private const string HomePage = "https://blrsamet.is-a.dev/";

        public Browser() : this(HomePage) { }

        public Browser(string startUrl) : base("Web Tarayicisi")
        {
            _startUrl = string.IsNullOrWhiteSpace(startUrl) ? HomePage : startUrl;
        }

        public override void Load()
        {
            if (Window == null)
                return;

            _closing = false;
            Window.Title = "Web Tarayicisi";

            _backButton = new Button("<", 12, 12, 42, 36) { ClickAction = GoBack };
            _forwardButton = new Button(">", 60, 12, 42, 36) { ClickAction = GoForward };
            _reloadButton = new Button("Yenile", 108, 12, 76, 36) { ClickAction = Reload };

            _addressBar = new TextBox(192, 12, 390, 36) { Text = HomePage, MaxLength = 512 };
            var goButton = new Button("Git", 590, 12, 52, 36) { ClickAction = NavigateFromAddress };

            _statusLabel = new Label("Hazir", 14, 58) { Width = 620 };
            _pageContent = new WebPage(14, 84, 628, 390) { Message = "Sayfa yukleniyor...", LinkClicked = NavigateLink };

            Window.AddControl(_backButton);
            Window.AddControl(_forwardButton);
            Window.AddControl(_reloadButton);
            Window.AddControl(_addressBar);
            Window.AddControl(goButton);
            Window.AddControl(_statusLabel);
            Window.AddControl(_pageContent);

            Window.UpdateSize();
            UpdateNavigationButtons();
            Navigate(_startUrl, 1);
        }

        private string NormalizeUrl(string url)
        {
            url = (url ?? "").Trim();

            if (string.IsNullOrWhiteSpace(url))
                return "";

            if (!url.Contains("://"))
                url = "https://" + url;

            return url;
        }

        private void NavigateFromAddress()
        {
            if (_addressBar == null)
                return;

            Navigate(_addressBar.Text, 1);
        }

        private void Navigate(string address, int historyMode)
        {
            if (_loading || _closing || _addressBar == null || _pageContent == null || _statusLabel == null)
                return;

            string url = NormalizeUrl(address);

            if (string.IsNullOrWhiteSpace(url))
                return;

            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
            {
                _statusLabel.Text = "Desteklenmeyen adres";
                return;
            }

            _addressBar.Text = url;
            _pageContent.ShowMessage("Sayfa yukleniyor...");
            _statusLabel.Text = "Baglaniyor: " + url;
            _navigationMode = historyMode;
            _navigationTarget = historyMode == 2 ? _historyIndex - 1 : historyMode == 3 ? _historyIndex + 1 : -1;
            _loading = true;

            _workerThread = new Thread(() =>
            {
                HtmlPageDocument? document = null;
                string? error = null;
                string status = "";

                try
                {
                    var client = new HTTPClient(url) { TimeoutSeconds = 20 };
                    HTTPResponse response = client.Get();

                    status = response.StatusCode + " " + response.StatusText;

                    if (response.StatusCode < 200 || response.StatusCode >= 400)
                        throw new Exception("HTTP " + status);

                    string html = Encoding.UTF8.GetString(response.Body);
                    List<JsScriptEntry> externalScripts = new List<JsScriptEntry>();
                    foreach (string scriptSrc in SimpleJsEngine.ExtractScriptSources(html))
                    {
                        try
                        {
                            string scriptUrl = ResolveLink(url, scriptSrc);
                            if (!scriptUrl.StartsWith("http://") && !scriptUrl.StartsWith("https://"))
                                continue;

                            var jsClient = new HTTPClient(scriptUrl) { TimeoutSeconds = 15 };
                            HTTPResponse jsResponse = jsClient.Get();
                            if (jsResponse.StatusCode >= 200 && jsResponse.StatusCode < 400 && jsResponse.Body != null)
                            {
                                externalScripts.Add(new JsScriptEntry
                                {
                                    Src = scriptUrl,
                                    Code = Encoding.UTF8.GetString(jsResponse.Body)
                                });
                            }
                        }
                        catch
                        {
                            // Harici JS yüklenemezse sayfa render'ını bozmadan devam et
                        }
                    }

                    html = SimpleJsEngine.ApplyScripts(html, externalScripts);

                    CssStyleSheet externalSheet = new CssStyleSheet();
                    foreach (string cssHref in HtmlDocumentParser.ExtractStylesheetLinks(html))
                    {
                        try
                        {
                            string cssUrl = ResolveLink(url, cssHref);
                            if (!cssUrl.StartsWith("http://") && !cssUrl.StartsWith("https://"))
                                continue;

                            var cssClient = new HTTPClient(cssUrl) { TimeoutSeconds = 10 };
                            HTTPResponse cssResponse = cssClient.Get();
                            if (cssResponse.StatusCode >= 200 && cssResponse.StatusCode < 400 && cssResponse.Body != null)
                            {
                                string cssText = Encoding.UTF8.GetString(cssResponse.Body);
                                externalSheet.Merge(CssStyleSheetParser.Parse(cssText));
                            }
                        }
                        catch
                        {
                            // Harici CSS yüklenemezse sayfa render'ını bozmadan devam et
                        }
                    }

                    document = HtmlDocumentParser.Parse(html, externalSheet);
                    foreach (HtmlPageBlock block in document.Blocks)
                    {
                        foreach (HtmlPageRun run in block.Runs)
                        {
                            if (string.IsNullOrWhiteSpace(run.ImageUrl))
                                continue;

                            try
                            {
                                string imgUrl = ResolveLink(url, run.ImageUrl);
                                if (!imgUrl.StartsWith("http://") && !imgUrl.StartsWith("https://"))
                                    continue;

                                var imgClient = new HTTPClient(imgUrl) { TimeoutSeconds = 15 };
                                HTTPResponse imgResponse = imgClient.Get();
                                if (imgResponse.StatusCode >= 200 && imgResponse.StatusCode < 400 && imgResponse.Body != null && imgResponse.Body.Length >= 8)
                                {
                                    // PNG imza kontrolü (\x89PNG)
                                    if (imgResponse.Body[0] == 0x89 && imgResponse.Body[1] == 0x50 && imgResponse.Body[2] == 0x4E && imgResponse.Body[3] == 0x47)
                                    {
                                        run.ImageBytes = imgResponse.Body;
                                    }
                                    else
                                    {
                                        string bodyText = Encoding.UTF8.GetString(imgResponse.Body);
                                        if (bodyText.Contains("<svg", StringComparison.OrdinalIgnoreCase))
                                        {
                                            byte[]? pngBytes = TryRenderSvgBadgeToPng(bodyText, out int bw, out int bh);
                                            if (pngBytes != null)
                                            {
                                                run.ImageBytes = pngBytes;
                                                run.ImageWidth = bw;
                                                run.ImageHeight = bh;
                                            }
                                        }
                                    }
                                }
                            }
                            catch
                            {
                                // Resim yüklenemezse alt metin rozetiyle devam et
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }

                lock (_resultLock)
                {
                    if (!_closing)
                    {
                        _pendingDocument = document;
                        _pendingError = error;
                        _pendingStatus = status;
                        _pendingUrl = url;
                        _pendingResult = true;
                    }
                }
            });

            _workerThread.Start();
            Init.MarkSceneDirty();
        }

        private void NavigateLink(string href)
        {
            if (string.IsNullOrWhiteSpace(href) || href.StartsWith("#"))
                return;

            string target = ResolveLink(_historyIndex >= 0 ? _history[_historyIndex] : HomePage, href);
            Navigate(target, 1);
        }

        private string ResolveLink(string currentUrl, string href)
        {
            href = href.Trim();

            if (href.StartsWith("http://") || href.StartsWith("https://"))
                return href;

            int schemeEnd = currentUrl.IndexOf("://");
            if (schemeEnd < 0)
                return NormalizeUrl(href);

            string scheme = currentUrl.Substring(0, schemeEnd);
            string remainder = currentUrl.Substring(schemeEnd + 3);
            int hostEnd = remainder.IndexOf('/');
            string origin = scheme + "://" + (hostEnd < 0 ? remainder : remainder.Substring(0, hostEnd));

            if (href.StartsWith("//"))
                return scheme + ":" + href;

            if (href.StartsWith("/"))
                return origin + href;

            int queryIndex = currentUrl.IndexOfAny(new[] { '?', '#' });
            if (queryIndex >= 0)
                currentUrl = currentUrl.Substring(0, queryIndex);

            int lastSlash = currentUrl.LastIndexOf('/');
            string directory = lastSlash >= schemeEnd + 3 ? currentUrl.Substring(0, lastSlash + 1) : origin + "/";

            return directory + href;
        }

        public override void Update()
        {
            base.Update();

            if (_pageContent != null)
            {
                int targetW = Math.Max(120, Window.Width - 28);
                int targetH = Math.Max(120, Window.Height - 108);
                if (_pageContent.Width != targetW || _pageContent.Height != targetH)
                {
                    _pageContent.Width = targetW;
                    _pageContent.Height = targetH;
                    if (_statusLabel != null)
                        _statusLabel.Width = Math.Max(120, Window.Width - 28);
                    _pageContent.Invalidate();
                }
            }

            HtmlPageDocument? document = null;
            string? error = null;
            string? status = null;
            string? url = null;
            bool hasResult = false;

            lock (_resultLock)
            {
                if (_pendingResult)
                {
                    document = _pendingDocument;
                    error = _pendingError;
                    status = _pendingStatus;
                    url = _pendingUrl;
                    _pendingDocument = null;
                    _pendingError = null;
                    _pendingStatus = null;
                    _pendingUrl = null;
                    _pendingResult = false;
                    hasResult = true;
                }
            }

            if (!hasResult)
                return;

            _loading = false;

            if (error != null)
            {
                _pageContent?.ShowMessage("Sayfa yuklenemedi.\n\n" + error);

                if (_statusLabel != null)
                    _statusLabel.Text = "Hata: " + error;

                Init.MarkSceneDirty();
                return;
            }

            if (_pageContent != null)
                _pageContent.SetDocument(document ?? new HtmlPageDocument());

            if (_statusLabel != null)
                _statusLabel.Text = "Yuklendi: " + status;

            if (url != null)
            {
                if (_navigationMode == 1)
                {
                    if (_historyIndex < _history.Count - 1)
                        _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);

                    _history.Add(url);
                    _historyIndex = _history.Count - 1;
                }
                else if (_navigationMode == 2 || _navigationMode == 3)
                {
                    _historyIndex = _navigationTarget;
                }
            }

            UpdateNavigationButtons();
            Init.MarkSceneDirty();
        }

        private void GoBack()
        {
            if (_loading || _historyIndex <= 0)
                return;

            Navigate(_history[_historyIndex - 1], 2);
        }

        private void GoForward()
        {
            if (_loading || _historyIndex >= _history.Count - 1)
                return;

            Navigate(_history[_historyIndex + 1], 3);
        }

        private void Reload()
        {
            if (_loading)
                return;

            if (_historyIndex >= 0 && _historyIndex < _history.Count)
                Navigate(_history[_historyIndex], 0);
            else
                Navigate(HomePage, 1);
        }

        private void UpdateNavigationButtons()
        {
            if (_backButton != null)
                _backButton.Visible = _historyIndex > 0;

            if (_forwardButton != null)
                _forwardButton.Visible = _historyIndex >= 0 && _historyIndex < _history.Count - 1;

            Init.MarkSceneDirty();
        }

        public override bool OnKeyDown(KeyEvent keyEvent)
        {
            if (keyEvent.Key == Key.Enter && _addressBar != null && _addressBar.Focused)
            {
                NavigateFromAddress();
                return true;
            }

            return false;
        }

        public override void Close()
        {
            _closing = true;
        }

        private static byte[]? TryRenderSvgBadgeToPng(string svg, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (string.IsNullOrWhiteSpace(svg))
                return null;

            // <rect ... width=".." fill=".."> bloklarını ve <text ...>..</text> metinlerini çıkar
            var rectMatches = global::System.Text.RegularExpressions.Regex.Matches(
                svg,
                @"<rect\b[^>]*\bfill\s*=\s*[""']([^""']+)[""'][^>]*>",
                global::System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            uint leftColor = 0xFF1A1D22;
            uint rightColor = 0xFF242B36;
            int colorIdx = 0;
            foreach (global::System.Text.RegularExpressions.Match rm in rectMatches)
            {
                string tag = rm.Value;
                if (tag.Contains("url(#", StringComparison.OrdinalIgnoreCase))
                    continue;
                uint parsed = ParseHexColor(rm.Groups[1].Value, colorIdx == 0 ? leftColor : rightColor);
                if (colorIdx == 0) leftColor = parsed;
                else if (colorIdx == 1) { rightColor = parsed; break; }
                colorIdx++;
            }

            var texts = new List<string>();
            foreach (global::System.Text.RegularExpressions.Match tm in global::System.Text.RegularExpressions.Regex.Matches(
                svg,
                @"<text\b[^>]*>(.*?)</text>",
                global::System.Text.RegularExpressions.RegexOptions.IgnoreCase | global::System.Text.RegularExpressions.RegexOptions.Singleline))
            {
                string t = global::System.Net.WebUtility.HtmlDecode(global::System.Text.RegularExpressions.Regex.Replace(tm.Groups[1].Value, "<[^>]+>", "")).Trim();
                if (!string.IsNullOrEmpty(t) && (texts.Count == 0 || texts[texts.Count - 1] != t))
                    texts.Add(t);
            }

            if (texts.Count == 0)
                return null;

            string leftText = texts[0];
            string rightText = texts.Count > 1 ? texts[1] : "";

            int leftW = Math.Max(24, leftText.Length * 6 + 12);
            int rightW = string.IsNullOrEmpty(rightText) ? 0 : Math.Max(24, rightText.Length * 6 + 12);
            width = Math.Clamp(leftW + rightW, 32, 320);
            height = 20;

            uint[] pixels = new uint[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = (x < leftW || rightW == 0) ? leftColor : rightColor;
            }

            DrawMiniText(pixels, width, height, leftText, 6, 6, 0xFFE4E2DD);
            if (rightW > 0)
                DrawMiniText(pixels, width, height, rightText, leftW + 6, 6, 0xFFFFFFFF);

            return EncodeRgbaPng(pixels, width, height);
        }

        private static uint ParseHexColor(string hex, uint fallback)
        {
            hex = hex.Trim();
            if (!hex.StartsWith("#"))
                return fallback;
            string h = hex.Substring(1);
            try
            {
                if (h.Length == 3)
                {
                    byte r = Convert.ToByte(new string(h[0], 2), 16);
                    byte g = Convert.ToByte(new string(h[1], 2), 16);
                    byte b = Convert.ToByte(new string(h[2], 2), 16);
                    return (uint)(0xFF000000 | (r << 16) | (g << 8) | b);
                }
                if (h.Length == 6)
                {
                    byte r = Convert.ToByte(h.Substring(0, 2), 16);
                    byte g = Convert.ToByte(h.Substring(2, 2), 16);
                    byte b = Convert.ToByte(h.Substring(4, 2), 16);
                    return (uint)(0xFF000000 | (r << 16) | (g << 8) | b);
                }
            }
            catch { }
            return fallback;
        }

        private static void DrawMiniText(uint[] pixels, int w, int h, string text, int startX, int startY, uint color)
        {
            int cx = startX;
            foreach (char ch in text)
            {
                if (cx + 5 >= w) break;
                byte[] glyph = GetMiniGlyph(ch);
                for (int row = 0; row < 7; row++)
                {
                    int py = startY + row;
                    if (py < 0 || py >= h) continue;
                    byte bits = glyph[row];
                    for (int col = 0; col < 5; col++)
                    {
                        if ((bits & (1 << (4 - col))) != 0)
                        {
                            int px = cx + col;
                            if (px >= 0 && px < w)
                                pixels[py * w + px] = color;
                        }
                    }
                }
                cx += 6;
            }
        }

        private static byte[] GetMiniGlyph(char c)
        {
            char u = char.ToUpperInvariant(c);
            return u switch
            {
                'A' => new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
                'B' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
                'C' => new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
                'D' => new byte[] { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E },
                'E' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
                'F' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 },
                'G' => new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F },
                'H' => new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
                'I' => new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
                'J' => new byte[] { 0x07, 0x02, 0x02, 0x02, 0x02, 0x12, 0x0C },
                'K' => new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 },
                'L' => new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
                'M' => new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 },
                'N' => new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
                'O' => new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
                'P' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 },
                'Q' => new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D },
                'R' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
                'S' => new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E },
                'T' => new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
                'U' => new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
                'V' => new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 },
                'W' => new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 },
                'X' => new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 },
                'Y' => new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 },
                'Z' => new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F },
                '0' => new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
                '1' => new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
                '2' => new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F },
                '3' => new byte[] { 0x1F, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0E },
                '4' => new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 },
                '5' => new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
                '6' => new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E },
                '7' => new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
                '8' => new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
                '9' => new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C },
                '-' => new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 },
                '.' => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C },
                ' ' => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 },
                _ => new byte[] { 0x00, 0x00, 0x0E, 0x0A, 0x0E, 0x00, 0x00 }
            };
        }

        private static byte[] EncodeRgbaPng(uint[] pixels, int w, int h)
        {
            using var ms = new MemoryStream();
            ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            byte[] ihdr = new byte[13];
            WriteBE32(ihdr, 0, (uint)w);
            WriteBE32(ihdr, 4, (uint)h);
            ihdr[8] = 8; // bit depth
            ihdr[9] = 6; // RGBA
            WriteChunk(ms, "IHDR", ihdr);

            byte[] raw = new byte[h * (1 + w * 4)];
            for (int y = 0; y < h; y++)
            {
                int rowStart = y * (1 + w * 4);
                raw[rowStart] = 0;
                for (int x = 0; x < w; x++)
                {
                    uint p = pixels[y * w + x];
                    int idx = rowStart + 1 + x * 4;
                    raw[idx] = (byte)((p >> 16) & 0xFF);
                    raw[idx + 1] = (byte)((p >> 8) & 0xFF);
                    raw[idx + 2] = (byte)(p & 0xFF);
                    raw[idx + 3] = (byte)((p >> 24) & 0xFF);
                }
            }

            using var compressed = new MemoryStream();
            using (var zlib = new global::System.IO.Compression.ZLibStream(compressed, global::System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
                zlib.Write(raw, 0, raw.Length);
            WriteChunk(ms, "IDAT", compressed.ToArray());
            WriteChunk(ms, "IEND", Array.Empty<byte>());
            return ms.ToArray();
        }

        private static void WriteChunk(Stream s, string type, byte[] data)
        {
            byte[] lenBuf = new byte[4];
            WriteBE32(lenBuf, 0, (uint)data.Length);
            s.Write(lenBuf, 0, 4);

            byte[] typeBytes = Encoding.ASCII.GetBytes(type);
            s.Write(typeBytes, 0, 4);
            if (data.Length > 0) s.Write(data, 0, data.Length);

            uint crc = 0xFFFFFFFF;
            foreach (byte b in typeBytes) crc = UpdateCrc(crc, b);
            foreach (byte b in data) crc = UpdateCrc(crc, b);
            crc ^= 0xFFFFFFFF;
            byte[] crcBuf = new byte[4];
            WriteBE32(crcBuf, 0, crc);
            s.Write(crcBuf, 0, 4);
        }

        private static uint UpdateCrc(uint crc, byte b)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            return crc;
        }

        private static void WriteBE32(byte[] buf, int offset, uint val)
        {
            buf[offset] = (byte)(val >> 24);
            buf[offset + 1] = (byte)(val >> 16);
            buf[offset + 2] = (byte)(val >> 8);
            buf[offset + 3] = (byte)(val & 0xFF);
        }
    }
}