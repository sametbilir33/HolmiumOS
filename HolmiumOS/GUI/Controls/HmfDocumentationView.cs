using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using HolmiumOS.GUI;

namespace HolmiumOS.GUI.Controls
{
    internal sealed class HmfDocumentationView : Control
    {
        private sealed class GuideBlock
        {
            public string Heading { get; }
            public string Text { get; }
            public bool IsCode { get; }

            private GuideBlock(string heading, string text, bool isCode)
            {
                Heading = heading;
                Text = text;
                IsCode = isCode;
            }

            public static GuideBlock Section(string text) => new GuideBlock(text, "", false);
            public static GuideBlock Paragraph(string text) => new GuideBlock("", text, false);
            public static GuideBlock Code(string text) => new GuideBlock("", text, true);
        }

        private sealed class GuidePage
        {
            public string TabTitle { get; }
            public string Title { get; }
            public string Summary { get; }
            public GuideBlock[] Blocks { get; }

            public GuidePage(string tabTitle, string title, string summary, params GuideBlock[] blocks)
            {
                TabTitle = tabTitle;
                Title = title;
                Summary = summary;
                Blocks = blocks;
            }
        }

        private static readonly GuidePage[] Pages =
        {
            new GuidePage(
                "Başlangıç",
                "H#'a ilk bakış",
                "Olay tabanlı Holmium dili. Kodunu Main.hmf dosyasına yaz.",
                GuideBlock.Section("Zorunlu kütüphane"),
                GuideBlock.Paragraph("Arayüz API'leri için ilk satıra ekle."),
                GuideBlock.Code("using Holmium;"),
                GuideBlock.Section("Üst düzey olay metotları"),
                GuideBlock.Paragraph("Handler adı: Button Name + _Click."),
                GuideBlock.Code("void Button1_Click()\n{\n    MessageBox(\"Hello from H#\");\n}")),
            new GuidePage(
                "İlk uygulama",
                "İlk H# uygulaman",
                "Button1 ve Label1 başlangıç formunda hazır.",
                GuideBlock.Section("Tıklama metodunu yaz"),
                GuideBlock.Paragraph("Main.hmf sekmesine geç ve F5'e bas."),
                GuideBlock.Code("using Holmium;\n\nvoid Button1_Click()\n{\n    MessageBox(\"Hello from H#\");\n    Label1.Text = \"It works!\";\n}"),
                GuideBlock.Paragraph("Button1 mesaj gösterir, Label1'i günceller.")),
            new GuidePage(
                "Kontroller",
                "Girdi oku, arayüzü güncelle",
                "Kontrolleri Properties'teki Name değeriyle kullan.",
                GuideBlock.Section("TextBox'tan oku, Label'ı güncelle"),
                GuideBlock.Paragraph("NameInput=TextBox; Greeting=Label; SayHello=Button."),
                GuideBlock.Code("void SayHello_Click() { Greeting.Text = \"Hello, \" + NameInput.Text; }"),
                GuideBlock.Section("ListBox'a öğe ekle"),
                GuideBlock.Paragraph("TaskList=ListBox; TaskInput=TextBox; AddTask=Button."),
                GuideBlock.Code("void AddTask_Click() { TaskList.AddItem(TaskInput.Text); }")),
            new GuidePage(
                "Söz dizimi",
                "Dil ve standart API",
                "H# C# benzeri, güvenli bir alt kümedir.",
                GuideBlock.Section("Metin ve ifadeler"),
                GuideBlock.Paragraph("Metin sabitleri, kontrol.Text ve yerel string değişkenleri desteklenir."),
                GuideBlock.Code("string greeting = NameInput.Text;\nGreeting.Text = greeting;"),
                GuideBlock.Section("Desteklenen arayüz API'leri"),
                GuideBlock.Paragraph("MessageBox; Button/Label/TextBox.Text; ListBox.AddItem ve Clear."),
                GuideBlock.Paragraph("Komutlar ; ile biter. Koşul, döngü ve dosya erişimi desteklenmez."))
        };

        private int _selectedPage;
        private bool _wasLeftDown;

        private static readonly Color Background = Color.FromArgb(29, 30, 35);
        private static readonly Color HeaderBackground = Color.FromArgb(37, 39, 46);
        private static readonly Color CodeBackground = Color.FromArgb(23, 24, 28);
        private static readonly Color CodeBorder = Color.FromArgb(59, 62, 72);
        private static readonly Color HeadingColor = Color.FromArgb(229, 235, 246);
        private static readonly Color BodyColor = Color.FromArgb(190, 195, 207);
        private static readonly Color CodeColor = Color.FromArgb(198, 225, 255);

        public HmfDocumentationView(int x, int y, int width, int height)
            : base(x, y, width, height)
        {
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0)
                return;

            ControlVisuals.FillRoundedRectAA(canvas, Background, X, Y, Width, Height, 9f);
            ControlVisuals.DrawRoundedOutlineAA(canvas, ControlVisuals.Border, X, Y, Width, Height, 9f);
            ControlVisuals.FillRoundedRectAA(canvas, HeaderBackground, X + 1, Y + 1, Width - 2, 31, 8f);
            ControlVisuals.TextAt(canvas, "HOLMIUM  /  H# REHBER", ControlVisuals.Accent, X + 14, Y + 8);

            GuidePage page = Pages[_selectedPage];
            int innerX = X + 16;
            int innerWidth = Math.Max(1, Width - 32);
            int lineHeight = ControlVisuals.TextHeight() + 1;

            ControlVisuals.TextAt(canvas, ControlVisuals.Ellipsis(page.Title, innerWidth), HeadingColor, innerX, Y + 42);
            List<string> summaryLines = WrapText(page.Summary, innerWidth);
            int summaryY = Y + 68;
            DrawUiLines(canvas, summaryLines, BodyColor, innerX, summaryY, lineHeight);

            int tabY = summaryY + Math.Max(2, summaryLines.Count) * lineHeight + 8;
            DrawTabs(canvas, tabY);
            int contentY = tabY + 40;
            int bottom = Y + Height - 12;

            for (int i = 0; i < page.Blocks.Length; i++)
            {
                GuideBlock block = page.Blocks[i];
                if (block.IsCode)
                    contentY = DrawCodeBlock(canvas, block.Text, innerX, contentY, innerWidth, bottom, lineHeight);
                else if (block.Heading.Length > 0)
                {
                    if (contentY + lineHeight > bottom)
                        break;
                    ControlVisuals.TextAt(canvas, block.Heading, HeadingColor, innerX, contentY);
                    contentY += lineHeight + 1;
                }
                else
                {
                    List<string> lines = WrapText(block.Text, innerWidth);
                    if (contentY + lines.Count * lineHeight > bottom)
                        break;
                    DrawUiLines(canvas, lines, BodyColor, innerX, contentY, lineHeight);
                    contentY += lines.Count * lineHeight + 6;
                }
            }
        }

        public override void UpdateInput(int mouseX, int mouseY, bool leftDown)
        {
            base.UpdateInput(mouseX, mouseY, leftDown);
            bool justPressed = leftDown && !_wasLeftDown;
            if (justPressed)
                SelectPageAt(mouseX, mouseY);
            _wasLeftDown = leftDown;
        }

        public override void Click()
        {
        }

        public override void ClickAt(int mouseX, int mouseY)
        {
            SelectPageAt(mouseX, mouseY);
        }

        private void DrawTabs(Canvas canvas, int y)
        {
            int tabWidth = Math.Max(1, Width / Pages.Length);
            int tabHeight = 30;
            for (int i = 0; i < Pages.Length; i++)
            {
                int x = X + i * tabWidth;
                int width = i == Pages.Length - 1 ? X + Width - x : tabWidth;
                bool selected = i == _selectedPage;
                if (selected)
                {
                    ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.SurfaceHover, x + 2, y, width - 4, tabHeight, 6f);
                    ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.Accent, x + 8, y + tabHeight - 3, width - 16, 2, 1f);
                }

                int textWidth = ControlVisuals.TextWidth(Pages[i].TabTitle);
                int textX = x + Math.Max(7, (width - textWidth) / 2);
                ControlVisuals.TextAt(canvas,
                    ControlVisuals.Ellipsis(Pages[i].TabTitle, Math.Max(0, width - 12)),
                    selected ? HeadingColor : ControlVisuals.Muted,
                    textX,
                    y + 6);
            }
        }

        private int DrawCodeBlock(Canvas canvas, string code, int x, int y, int width, int bottom, int lineHeight)
        {
            int numberWidth = MeasureCode("00") + 5;
            WrapCodeLines(code, Math.Max(1, width - numberWidth - 24), out List<string> lines, out List<string> numbers);
            int height = lines.Count * lineHeight + 12;
            if (y + height > bottom)
                return bottom;

            ControlVisuals.FillRoundedRectAA(canvas, CodeBackground, x, y, width, height, 6f);
            ControlVisuals.DrawRoundedOutlineAA(canvas, CodeBorder, x, y, width, height, 6f);
            ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.Accent, x, y + 7, 3, Math.Max(1, height - 14), 1f);

            int textY = y + 6;
            int codeX = x + 12;
            int numberX = x + 7;
            for (int i = 0; i < lines.Count; i++)
            {
                DrawMonoText(canvas, numbers[i], ControlVisuals.Muted, numberX, textY);
                DrawMonoText(canvas, lines[i],
                    CodeColor,
                    codeX + numberWidth,
                    textY);
                textY += lineHeight;
            }

            return y + height + 8;
        }

        private void SelectPageAt(int mouseX, int mouseY)
        {
            int lineHeight = ControlVisuals.TextHeight() + 1;
            int summaryLines = WrapText(Pages[_selectedPage].Summary, Math.Max(1, Width - 32)).Count;
            int tabY = Y + 68 + Math.Max(2, summaryLines) * lineHeight + 8;
            if (mouseY < tabY || mouseY > tabY + 30 || mouseX < X || mouseX >= X + Width)
                return;

            int tabWidth = Math.Max(1, Width / Pages.Length);
            int index = Math.Clamp((mouseX - X) / tabWidth, 0, Pages.Length - 1);
            if (_selectedPage != index)
            {
                _selectedPage = index;
                Invalidate();
            }
        }

        private static List<string> WrapText(string text, int width)
        {
            var lines = new List<string>();
            string[] words = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string current = "";
            for (int i = 0; i < words.Length; i++)
            {
                string next = current.Length == 0 ? words[i] : current + " " + words[i];
                if (current.Length > 0 && ControlVisuals.TextWidth(next) > width)
                {
                    lines.Add(current);
                    current = ControlVisuals.Ellipsis(words[i], width);
                }
                else
                    current = next;
            }

            if (current.Length > 0)
                lines.Add(current);
            return lines;
        }

        private static void DrawUiLines(Canvas canvas, List<string> lines, Color color, int x, int y, int lineHeight)
        {
            for (int i = 0; i < lines.Count; i++)
                ControlVisuals.TextAt(canvas, lines[i], color, x, y + i * lineHeight);
        }

        private static int MeasureCode(string text)
        {
            Font font = FontManager.MonoFont;
            return font is TrueTypeFont trueTypeFont
                ? trueTypeFont.MeasureString(text, FontManager.MonoFontSize)
                : font.MeasureString(text);
        }

        private static void WrapCodeLines(string code, int width, out List<string> lines, out List<string> numbers)
        {
            lines = new List<string>();
            numbers = new List<string>();
            string[] sourceLines = code.Split('\n');
            for (int i = 0; i < sourceLines.Length; i++)
            {
                string remaining = sourceLines[i];
                bool firstSegment = true;
                do
                {
                    int count = remaining.Length;
                    while (count > 1 && MeasureCode(remaining.Substring(0, count)) > width)
                        count--;

                    lines.Add(remaining.Substring(0, count));
                    numbers.Add(firstSegment ? (i + 1).ToString() : "");
                    remaining = remaining.Substring(count);
                    firstSegment = false;
                }
                while (remaining.Length > 0);
            }
        }

        private static void DrawMonoText(Canvas canvas, string text, Color color, int x, int y)
        {
            Font font = FontManager.MonoFont;
            if (font is TrueTypeFont trueTypeFont)
                canvas.DrawString(text ?? "", trueTypeFont, FontManager.MonoFontSize, color, x, y);
            else
                canvas.DrawString(text ?? "", font, color, x, y);
        }
    }
}
