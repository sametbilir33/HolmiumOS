using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace HolmiumOS.GUI.Controls
{
    public class Label : Control
    {
        public string Text;

        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);

        public Label(string text, int x, int y)
            : base(x, y, MeasureWidth(text), MeasureHeight())
        {
            Text = text ?? "";
        }

        private static int MeasureWidth(string? text)
        {
            string value = text ?? "";
            Font font = FontManager.UiFont;

            if (font is TrueTypeFont trueTypeFont)
                return trueTypeFont.MeasureString(value, FontManager.UiFontSize);

            return value.Length * font.Width;
        }

        private static int MeasureHeight()
        {
            Font font = FontManager.UiFont;

            if (font is TrueTypeFont trueTypeFont)
                return trueTypeFont.GetLineHeight(FontManager.UiFontSize);

            return font.Height;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null)
                return;

            string value = Text ?? "";
            Font font = FontManager.UiFont;

            if (font is TrueTypeFont trueTypeFont)
            {
                canvas.DrawString(value, trueTypeFont, FontManager.UiFontSize, TextColor, X, Y);
            }
            else
            {
                canvas.DrawString(value, font, TextColor, X, Y);
            }
        }

        public override void Click() { }
    }
}