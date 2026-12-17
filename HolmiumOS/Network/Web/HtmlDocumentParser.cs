using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HolmiumOS.Network.Web
{
    public sealed class HtmlPageDocument
    {
        public string Title = "Web Sayfasi";
        public string? BackgroundColor;
        public List<HtmlPageBlock> Blocks = new List<HtmlPageBlock>();
    }

    public sealed class HtmlPageBlock
    {
        public string Tag = "p";
        public Dictionary<string, string> Style = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public List<HtmlPageRun> Runs = new List<HtmlPageRun>();
    }

    public sealed class HtmlPageRun
    {
        public string Text = "";
        public string? Href;
        public string? ImageUrl;
        public byte[]? ImageBytes;
        public int ImageWidth;
        public int ImageHeight;
        public Dictionary<string, string> Style = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public static class HtmlDocumentParser
    {
        private sealed class Frame
        {
            public string Tag = "";
            public string? Id;
            public string? ClassNames;
            public string? Href;
            public bool Skip;
            public bool Preformatted;
            public Dictionary<string, string> Style = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly Regex TokenRegex = new Regex(@"<[^>]+>|[^<]+", RegexOptions.Singleline);
        private static readonly Regex AttributeRegex = new Regex(@"([a-zA-Z_:][a-zA-Z0-9_:\-\.]*)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.Singleline);
        private static readonly Regex TagNameRegex = new Regex(@"^</?\s*([a-zA-Z0-9-]+)", RegexOptions.Singleline);
        private static readonly Regex NumericEntityRegex = new Regex(@"&#(x?[0-9a-fA-F]+);", RegexOptions.Compiled);

        private static readonly string[] BlockTags =
        {
            "address", "article", "aside", "blockquote", "div", "figcaption", "figure",
            "footer", "h1", "h2", "h3", "h4", "h5", "h6", "header", "li", "main",
            "nav", "ol", "p", "pre", "section", "ul", "table", "tr"
        };

        private static readonly HashSet<string> VoidTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr"
        };

        public static List<string> ExtractStylesheetLinks(string html)
        {
            List<string> links = new List<string>();
            if (string.IsNullOrEmpty(html))
                return links;

            foreach (Match match in Regex.Matches(html, @"<link\b([^>]*)>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                Dictionary<string, string> attrs = ParseAttributes(match.Groups[1].Value);
                if (!attrs.TryGetValue("rel", out string? rel))
                    continue;

                bool isStylesheet = false;
                foreach (string part in rel.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (part.Equals("stylesheet", StringComparison.OrdinalIgnoreCase))
                    {
                        isStylesheet = true;
                        break;
                    }
                }

                if (isStylesheet && attrs.TryGetValue("href", out string? href) && !string.IsNullOrWhiteSpace(href))
                    links.Add(href.Trim());
            }

            return links;
        }

        public static HtmlPageDocument Parse(string html, CssStyleSheet? externalSheet = null)
        {
            HtmlPageDocument document = new HtmlPageDocument();
            if (string.IsNullOrEmpty(html))
                return document;

            StringBuilder cssBuilder = new StringBuilder();
            if (externalSheet != null && externalSheet.Rules.Count > 0)
            {
                // Harici sayfa varsa önce onun kurallarını baz alalım
            }

            foreach (Match match in Regex.Matches(html, @"<style\b[^>]*>(.*?)</style\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
                cssBuilder.AppendLine(match.Groups[1].Value);

            Match titleMatch = Regex.Match(html, @"<title\b[^>]*>(.*?)</title\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (titleMatch.Success)
                document.Title = DecodeHtml(titleMatch.Groups[1].Value.Trim());

            CssStyleSheet cssRules = new CssStyleSheet();
            cssRules.Merge(externalSheet);

            string inlineCss = cssBuilder.ToString();
            if (!string.IsNullOrWhiteSpace(inlineCss))
            {
                CssStyleSheet parsedInline = CssStyleSheetParser.Parse(inlineCss);
                cssRules.Merge(parsedInline);
            }

            html = Regex.Replace(html, @"<(script|style|noscript|svg|template|iframe)\b[^>]*>.*?</\1\s*>", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            html = Regex.Replace(html, @"<!--.*?-->", "", RegexOptions.Singleline);

            List<Frame> stack = new List<Frame> { new Frame { Tag = "root" } };
            HtmlPageBlock? currentBlock = null;

            Action<string> newBlock = tag =>
            {
                Frame frame = stack[stack.Count - 1];
                currentBlock = new HtmlPageBlock
                {
                    Tag = tag,
                    Style = new Dictionary<string, string>(frame.Style, StringComparer.OrdinalIgnoreCase)
                };
                document.Blocks.Add(currentBlock);
            };

            Action ensureBlock = () =>
            {
                if (currentBlock == null)
                    newBlock("p");
            };

            foreach (Match token in TokenRegex.Matches(html))
            {
                string value = token.Value;

                if (!value.StartsWith("<"))
                {
                    Frame top = stack[stack.Count - 1];
                    if (top.Skip)
                        continue;

                    string text = DecodeHtml(value);
                    if (!top.Preformatted)
                    {
                        text = Regex.Replace(text, @"\s+", " ");
                        if (string.IsNullOrWhiteSpace(text))
                        {
                            if (currentBlock == null || currentBlock.Runs.Count == 0)
                                continue;

                            string prevText = currentBlock.Runs[currentBlock.Runs.Count - 1].Text;
                            if (prevText.EndsWith(" ") || prevText.EndsWith("\n"))
                                continue;

                            text = " ";
                        }
                    }
                    else if (text.Length == 0)
                    {
                        continue;
                    }

                    if (top.Style.TryGetValue("text-transform", out string? textTransform))
                    {
                        if (textTransform.Equals("uppercase", StringComparison.OrdinalIgnoreCase))
                            text = text.ToUpperInvariant();
                        else if (textTransform.Equals("lowercase", StringComparison.OrdinalIgnoreCase))
                            text = text.ToLowerInvariant();
                    }

                    ensureBlock();
                    HtmlPageRun run = new HtmlPageRun
                    {
                        Text = text,
                        Href = top.Href,
                        Style = new Dictionary<string, string>(top.Style, StringComparer.OrdinalIgnoreCase)
                    };

                    if (currentBlock!.Runs.Count > 0)
                    {
                        HtmlPageRun last = currentBlock.Runs[currentBlock.Runs.Count - 1];
                        if (!top.Preformatted && last.Href == run.Href && SameStyle(last.Style, run.Style))
                        {
                            last.Text += run.Text;
                            continue;
                        }
                    }

                    currentBlock.Runs.Add(run);
                    continue;
                }

                if (value.StartsWith("<!"))
                    continue;

                Match tagMatch = TagNameRegex.Match(value);
                if (!tagMatch.Success)
                    continue;

                string tag = tagMatch.Groups[1].Value.ToLowerInvariant();
                bool closing = value.StartsWith("</");
                bool selfClosing = value.EndsWith("/>") || VoidTags.Contains(tag);

                if (closing)
                {
                    for (int i = stack.Count - 1; i > 0; i--)
                    {
                        string poppedTag = stack[i].Tag;
                        stack.RemoveAt(i);
                        if (poppedTag == tag)
                            break;
                    }

                    if (IsBlockTag(tag))
                        currentBlock = null;

                    continue;
                }

                if (tag == "head" || tag == "title")
                {
                    stack.Add(new Frame
                    {
                        Tag = tag,
                        Skip = true,
                        Preformatted = stack[stack.Count - 1].Preformatted,
                        Style = new Dictionary<string, string>(stack[stack.Count - 1].Style, StringComparer.OrdinalIgnoreCase)
                    });
                    continue;
                }

                if (tag == "meta" || tag == "link" || tag == "base")
                    continue;

                if (tag == "br")
                {
                    if (currentBlock != null)
                        currentBlock.Runs.Add(new HtmlPageRun { Text = "\n" });
                    continue;
                }

                if (tag == "img")
                {
                    string imgAttrsText = tagMatch.Length <= value.Length ? value.Substring(tagMatch.Length) : "";
                    Dictionary<string, string> imgAttrs = ParseAttributes(imgAttrsText);
                    imgAttrs.TryGetValue("src", out string? imgSrc);
                    imgAttrs.TryGetValue("alt", out string? alt);
                    if (!string.IsNullOrWhiteSpace(imgSrc) || !string.IsNullOrWhiteSpace(alt))
                    {
                        ensureBlock();
                        Frame imgParent = stack[stack.Count - 1];
                        var badgeStyle = new Dictionary<string, string>(imgParent.Style, StringComparer.OrdinalIgnoreCase);
                        if (!badgeStyle.ContainsKey("background-color"))
                            badgeStyle["background-color"] = "#242b36";
                        if (!badgeStyle.ContainsKey("color"))
                            badgeStyle["color"] = "#88c0d0";
                        currentBlock!.Runs.Add(new HtmlPageRun
                        {
                            Text = !string.IsNullOrWhiteSpace(alt) ? "[" + alt.Trim() + "] " : "[img] ",
                            Href = imgParent.Href,
                            ImageUrl = imgSrc,
                            Style = badgeStyle
                        });
                    }
                    continue;
                }

                if (tag == "hr")
                {
                    currentBlock = null;
                    continue;
                }

                Frame parent = stack[stack.Count - 1];
                string attributes = tagMatch.Length <= value.Length ? value.Substring(tagMatch.Length) : "";
                Dictionary<string, string> attrs = ParseAttributes(attributes);

                string? id = attrs.TryGetValue("id", out string? rawId) ? rawId : null;
                string classNames = attrs.TryGetValue("class", out string? names) ? names : "";
                string inlineStyle = attrs.TryGetValue("style", out string? style) ? style : "";

                List<ElementMatchContext> ancestors = new List<ElementMatchContext>();
                for (int i = 1; i < stack.Count; i++)
                {
                    Frame f = stack[i];
                    if (f.Tag == "root") continue;
                    ancestors.Add(new ElementMatchContext
                    {
                        Tag = f.Tag,
                        Id = f.Id,
                        ClassNames = f.ClassNames
                    });
                }

                ElementMatchContext elementCtx = new ElementMatchContext
                {
                    Tag = tag,
                    Id = id,
                    ClassNames = classNames,
                    Ancestors = ancestors
                };

                Frame frameToAdd = new Frame
                {
                    Tag = tag,
                    Id = id,
                    ClassNames = classNames,
                    Href = parent.Href,
                    Skip = parent.Skip,
                    Preformatted = parent.Preformatted || tag == "pre" || tag == "code",
                    Style = CssStyleSheetParser.ResolveStyle(cssRules, elementCtx, parent.Style, inlineStyle)
                };

                ApplyDefaultTagHints(tag, frameToAdd.Style);

                // Üst kapsayıcıda (ör. <main>) max-width / margin: auto varsa alt bloklara aktar
                if (parent.Style.TryGetValue("max-width", out string? parentMaxW) && !frameToAdd.Style.ContainsKey("max-width"))
                    frameToAdd.Style["max-width"] = parentMaxW;
                if (parent.Style.TryGetValue("margin-left", out string? pml) && pml.Equals("auto", StringComparison.OrdinalIgnoreCase)
                    && parent.Style.TryGetValue("margin-right", out string? pmr) && pmr.Equals("auto", StringComparison.OrdinalIgnoreCase)
                    && !frameToAdd.Style.ContainsKey("margin-left") && !frameToAdd.Style.ContainsKey("margin-right"))
                {
                    frameToAdd.Style["margin-left"] = "auto";
                    frameToAdd.Style["margin-right"] = "auto";
                }

                if ((tag == "html" || tag == "body")
                    && frameToAdd.Style.TryGetValue("background-color", out string? pageBg)
                    && !string.IsNullOrWhiteSpace(pageBg)
                    && !pageBg.Equals("transparent", StringComparison.OrdinalIgnoreCase))
                {
                    document.BackgroundColor = pageBg;
                }

                if (tag == "a")
                {
                    if (attrs.TryGetValue("href", out string? href))
                        frameToAdd.Href = href;
                    if (!frameToAdd.Style.ContainsKey("color"))
                        frameToAdd.Style["color"] = "#0000EE";
                    if (!frameToAdd.Style.ContainsKey("text-decoration"))
                        frameToAdd.Style["text-decoration"] = "underline";
                }

                if (IsBlockTag(tag))
                {
                    currentBlock = null;
                    stack.Add(frameToAdd);
                    newBlock(tag);
                    if (tag == "li" && currentBlock != null)
                    {
                        currentBlock.Runs.Add(new HtmlPageRun
                        {
                            Text = "• ",
                            Style = new Dictionary<string, string>(frameToAdd.Style, StringComparer.OrdinalIgnoreCase)
                        });
                    }
                }
                else
                {
                    stack.Add(frameToAdd);
                }

                if (selfClosing)
                {
                    stack.RemoveAt(stack.Count - 1);
                    if (IsBlockTag(tag))
                        currentBlock = null;
                }
            }

            return document;
        }

        private static void ApplyDefaultTagHints(string tag, Dictionary<string, string> style)
        {
            if ((tag == "strong" || tag == "b" || tag == "h1" || tag == "h2" || tag == "h3") && !style.ContainsKey("font-weight"))
                style["font-weight"] = "bold";

            if ((tag == "em" || tag == "i" || tag == "cite" || tag == "address") && !style.ContainsKey("font-style"))
                style["font-style"] = "italic";

            if ((tag == "code" || tag == "pre" || tag == "kbd" || tag == "samp") && !style.ContainsKey("font-family"))
                style["font-family"] = "monospace";
        }

        private static Dictionary<string, string> ParseAttributes(string value)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (Match match in AttributeRegex.Matches(value))
            {
                string key = match.Groups[1].Value.ToLowerInvariant();
                string content = match.Groups[2].Success
                    ? match.Groups[2].Value
                    : match.Groups[3].Success
                        ? match.Groups[3].Value
                        : match.Groups[4].Value;
                result[key] = DecodeHtml(content);
            }

            return result;
        }

        private static bool SameStyle(Dictionary<string, string> a, Dictionary<string, string> b)
        {
            if (a.Count != b.Count)
                return false;

            foreach (var item in a)
                if (!b.TryGetValue(item.Key, out string? value) || value != item.Value)
                    return false;

            return true;
        }

        private static bool IsBlockTag(string tag)
        {
            foreach (string item in BlockTags)
                if (item == tag)
                    return true;
            return false;
        }

        private static string DecodeHtml(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            string decoded = value
                .Replace("&nbsp;", " ")
                .Replace("&amp;", "&")
                .Replace("&lt;", "<")
                .Replace("&gt;", ">")
                .Replace("&quot;", "\"")
                .Replace("&#39;", "'")
                .Replace("&apos;", "'")
                .Replace("&copy;", "©")
                .Replace("&reg;", "®")
                .Replace("&mdash;", "—")
                .Replace("&ndash;", "–")
                .Replace("&bull;", "•")
                .Replace("&hellip;", "…");

            return NumericEntityRegex.Replace(decoded, m =>
            {
                string numPart = m.Groups[1].Value;
                int codePoint = 0;
                bool ok = numPart.StartsWith("x", StringComparison.OrdinalIgnoreCase)
                    ? int.TryParse(numPart.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out codePoint)
                    : int.TryParse(numPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out codePoint);

                if (ok && codePoint > 0 && codePoint <= 0x10FFFF && !(codePoint >= 0xD800 && codePoint <= 0xDFFF))
                    return char.ConvertFromUtf32(codePoint);

                return m.Value;
            });
        }
    }
}