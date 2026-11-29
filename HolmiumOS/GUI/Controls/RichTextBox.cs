using System;
using System.Drawing;
using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace HolmiumOS.GUI.Controls
{
    public class RichTextBox : Control
    {
        public string Text = "";
        public int MaxLength = 2000;

        public int CaretIndex { get; set; } = 0;
        public int SelectionStart { get; set; } = -1;
        public int SelectionEnd { get; set; } = -1;

        public bool HasSelection =>
            SelectionStart >= 0 &&
            SelectionEnd >= 0 &&
            SelectionStart != SelectionEnd &&
            Text != null &&
            Text.Length > 0;

        public int SelectionMin => Math.Clamp(Math.Min(SelectionStart, SelectionEnd), 0, (Text ?? "").Length);
        public int SelectionMax => Math.Clamp(Math.Max(SelectionStart, SelectionEnd), 0, (Text ?? "").Length);

        private const int Padding = 8;
        private const float CornerRadius = 8f;

        private static readonly Color BackgroundColor = Color.FromArgb(35, 35, 39);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color FocusBorderColor = Color.FromArgb(96, 205, 255);
        private static readonly Color TextColor = Color.FromArgb(246, 245, 244);
        private static readonly Color SelectionColor = Color.FromArgb(53, 132, 228);
        private static readonly Color SelectedTextColor = Color.White;
        private static readonly Color CursorColor = Color.FromArgb(246, 245, 244);

        private Canvas? _boxCache;
        private bool _lastFocused;
        private int _lastWidth;
        private int _lastHeight;

        private bool _isDraggingSelection;
        private bool _wasLeftDown;

        public RichTextBox(int x, int y, int width, int height) : base(x, y, width, height)
        {
            _lastWidth = width;
            _lastHeight = height;
        }

        public void ClearSelection()
        {
            SelectionStart = -1;
            SelectionEnd = -1;
        }

        public string GetSelectedText()
        {
            if (!HasSelection) return "";
            int min = SelectionMin;
            int max = SelectionMax;
            return (Text ?? "").Substring(min, max - min);
        }
        public void DeleteSelection()
        {
            DeleteSelectionIfAny();
        }

        public void InsertTextAtCaret(string value)
        {
            if (string.IsNullOrEmpty(value)) return;

            Text ??= "";
            CaretIndex = Math.Clamp(CaretIndex, 0, Text.Length);

            DeleteSelectionIfAny();

            int allowed = Math.Max(0, MaxLength - Text.Length);
            if (allowed <= 0) return;

            string toInsert = value.Length > allowed ? value.Substring(0, allowed) : value;
            Text = Text.Insert(CaretIndex, toInsert);
            CaretIndex += toInsert.Length;
        }

        public void SelectAll()
        {
            Text ??= "";
            if (Text.Length == 0)
            {
                ClearSelection();
                CaretIndex = 0;
                return;
            }

            SelectionStart = 0;
            SelectionEnd = Text.Length;
            CaretIndex = Text.Length;
        }
        
        private bool DeleteSelectionIfAny()
        {
            if (!HasSelection) return false;

            string t = Text ?? "";
            int min = SelectionMin;
            int max = SelectionMax;

            Text = t.Substring(0, min) + t.Substring(max);
            CaretIndex = min;
            ClearSelection();
            return true;
        }

        private int HitTestCharIndex(int mouseX, int mouseY)
        {
            Text ??= "";
            Font font = FontManager.UiFont;
            int fontSize = FontManager.UiFontSize;
            int charHeight = font is TrueTypeFont ttf ? ttf.GetLineHeight(fontSize) : font.Height;

            int startX = X + Padding;
            int startY = Y + Padding;
            int maxRight = X + Width - Padding;
            int maxBottom = Y + Height - Padding - charHeight;

            if (Text.Length == 0) return 0;

            int row = Math.Max(0, (mouseY - startY) / Math.Max(1, charHeight));
            int currRow = 0;
            int currX = startX;
            int currY = startY;

            int lineStartIndex = 0;
            int bestIndex = Text.Length;

            for (int i = 0; i < Text.Length; i++)
            {
                char c = Text[i];

                if (c == '\n')
                {
                    if (currRow == row)
                    {
                        if (mouseX >= currX) return i;
                        break;
                    }

                    currRow++;
                    currX = startX;
                    currY += charHeight;
                    lineStartIndex = i + 1;

                    if (currY > maxBottom) break;
                    continue;
                }

                int charWidth = GetCharacterWidth(font, c, fontSize);
                if (currX + charWidth > maxRight)
                {
                    if (currRow == row)
                    {
                        if (mouseX >= currX) return i;
                        break;
                    }

                    currRow++;
                    currX = startX;
                    currY += charHeight;
                    lineStartIndex = i;

                    if (currY > maxBottom) break;
                }

                if (currRow == row)
                {
                    if (mouseX < currX + charWidth / 2)
                        return i;
                    bestIndex = i + 1;
                }

                currX += charWidth;
            }

            if (row > currRow) return Text.Length;
            return Math.Clamp(bestIndex, lineStartIndex, Text.Length);
        }

        // Pencere her karede (ekran koordinatına çevrilmiş X/Y ile) çağırabilir.
        public void UpdateSelection()
        {
            if (!Visible) return;

            int mx = (int)MouseManager.X;
            int my = (int)MouseManager.Y;
            bool leftDown = MouseManager.LeftButton;
            bool justPressed = leftDown && !_wasLeftDown;
            _wasLeftDown = leftDown;

            if (justPressed && base.Contains(mx, my))
            {
                Focused = true;
                int idx = HitTestCharIndex(mx, my);
                CaretIndex = idx;
                SelectionStart = idx;
                SelectionEnd = idx;
                _isDraggingSelection = true;
                Init.MarkSceneDirty();
            }
            else if (leftDown && _isDraggingSelection)
            {
                int idx = HitTestCharIndex(mx, my);
                SelectionEnd = idx;
                CaretIndex = idx;
                Init.MarkSceneDirty();
            }
            else if (!leftDown && _isDraggingSelection)
            {
                _isDraggingSelection = false;
                if (SelectionStart == SelectionEnd)
                    ClearSelection();
                Init.MarkSceneDirty();
            }
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }

        private static Color BlendAlpha(Color src, float coverage)
        {
            float clamped = Clamp01(coverage);
            int alpha = (int)(src.A * clamped);
            if (alpha <= 0) return Color.FromArgb(0, src.R, src.G, src.B);
            return Color.FromArgb(alpha, src.R, src.G, src.B);
        }

        private static void DrawCornerFillAA(Canvas canvas, Color color, float cx, float cy, float radius, int sx, int sy)
        {
            int minX = (int)Math.Floor(sx < 0 ? cx - radius - 1f : cx - 1f);
            int maxX = (int)Math.Ceiling(sx < 0 ? cx + 1f : cx + radius + 1f);
            int minY = (int)Math.Floor(sy < 0 ? cy - radius - 1f : cy - 1f);
            int maxY = (int)Math.Ceiling(sy < 0 ? cy + 1f : cy + radius + 1f);

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = sx < 0 ? (cx - (px + 0.5f)) : ((px + 0.5f) - cx);
                    float dy = sy < 0 ? (cy - (py + 0.5f)) : ((py + 0.5f) - cy);

                    if (dx <= 0f || dy <= 0f) continue;

                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float coverage = Clamp01(radius - dist + 0.5f);

                    Color pt = BlendAlpha(color, coverage);
                    if (pt.A > 0)
                        canvas.DrawPoint(pt, px, py);
                }
            }
        }

        private static void DrawCornerRingAA(Canvas canvas, Color color, float cx, float cy, float outerR, float innerR, int sx, int sy)
        {
            int minX = (int)Math.Floor(sx < 0 ? cx - outerR - 1f : cx - 1f);
            int maxX = (int)Math.Ceiling(sx < 0 ? cx + 1f : cx + outerR + 1f);
            int minY = (int)Math.Floor(sy < 0 ? cy - outerR - 1f : cy - 1f);
            int maxY = (int)Math.Ceiling(sy < 0 ? cy + 1f : cy + outerR + 1f);

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = sx < 0 ? (cx - (px + 0.5f)) : ((px + 0.5f) - cx);
                    float dy = sy < 0 ? (cy - (py + 0.5f)) : ((py + 0.5f) - cy);

                    if (dx <= -1f || dy <= -1f) continue;

                    float posDx = Math.Max(0f, dx);
                    float posDy = Math.Max(0f, dy);
                    float dist = (float)Math.Sqrt(posDx * posDx + posDy * posDy);

                    float outerCov = Clamp01(outerR - dist + 0.5f);
                    float innerCov = innerR > 0f ? Clamp01(dist - innerR + 0.5f) : 1f;
                    float cov = Math.Min(outerCov, innerCov);

                    Color pt = BlendAlpha(color, cov);
                    if (pt.A > 0)
                        canvas.DrawPoint(pt, px, py);
                }
            }
        }

        private static void FillRoundedRectAA(Canvas canvas, Color color, int x, int y, int width, int height, float radius)
        {
            if (canvas == null || width <= 0 || height <= 0) return;

            radius = Math.Max(0f, Math.Min(radius, Math.Min(width, height) / 2f));
            if (radius <= 0.5f)
            {
                canvas.DrawFilledRectangle(color, x, y, width, height);
                return;
            }

            int rCeil = (int)Math.Ceiling(radius);

            int midX = x + rCeil;
            int midW = width - rCeil * 2;
            if (midW > 0)
                canvas.DrawFilledRectangle(color, midX, y, midW, height);

            int midY = y + rCeil;
            int midH = height - rCeil * 2;
            if (midH > 0)
            {
                canvas.DrawFilledRectangle(color, x, midY, rCeil, midH);
                canvas.DrawFilledRectangle(color, x + width - rCeil, midY, rCeil, midH);
            }

            DrawCornerFillAA(canvas, color, x + radius, y + radius, radius, -1, -1);
            DrawCornerFillAA(canvas, color, x + width - radius, y + radius, radius, 1, -1);
            DrawCornerFillAA(canvas, color, x + radius, y + height - radius, radius, -1, 1);
            DrawCornerFillAA(canvas, color, x + width - radius, y + height - radius, radius, 1, 1);
        }

        private static void DrawRoundedOutlineAA(Canvas canvas, Color color, int x, int y, int width, int height, float radius, float thickness = 1f)
        {
            if (canvas == null || width <= 0 || height <= 0) return;

            radius = Math.Max(1f, Math.Min(radius, Math.Min(width, height) / 2f));
            float innerR = Math.Max(0f, radius - thickness);
            int rCeil = (int)Math.Ceiling(radius);

            if (width - rCeil * 2 > 0)
            {
                canvas.DrawLine(color, x + rCeil, y, x + width - rCeil - 1, y);
                canvas.DrawLine(color, x + rCeil, y + height - 1, x + width - rCeil - 1, y + height - 1);
            }

            if (height - rCeil * 2 > 0)
            {
                canvas.DrawLine(color, x, y + rCeil, x, y + height - rCeil - 1);
                canvas.DrawLine(color, x + width - 1, y + rCeil, x + width - 1, y + height - rCeil - 1);
            }

            DrawCornerRingAA(canvas, color, x + radius, y + radius, radius, innerR, -1, -1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + radius, radius, innerR, 1, -1);
            DrawCornerRingAA(canvas, color, x + radius, y + height - radius, radius, innerR, -1, 1);
            DrawCornerRingAA(canvas, color, x + width - radius, y + height - radius, radius, innerR, 1, 1);
        }

        private static int GetCharacterWidth(Font font, char character, int fontSize)
        {
            if (font is TrueTypeFont trueTypeFont)
                return Math.Max(1, (int)trueTypeFont.MeasureString(character.ToString(), fontSize));

            return Math.Max(1, (int)font.Width);
        }

        private void RebuildBoxCache(Color border)
        {
            if (_boxCache == null || _boxCache.Width != Width || _boxCache.Height != Height)
                _boxCache = new Canvas(Width, Height);

            _boxCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);

            FillRoundedRectAA(_boxCache, BackgroundColor, 0, 0, Width, Height, effRadius);
            DrawRoundedOutlineAA(_boxCache, border, 0, 0, Width, Height, effRadius, 1f);

            _lastFocused = Focused;
            _lastWidth = Width;
            _lastHeight = Height;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            Text ??= "";
            CaretIndex = Math.Clamp(CaretIndex, 0, Text.Length);

            Font font = FontManager.UiFont;
            int fontSize = FontManager.UiFontSize;
            int charHeight = font is TrueTypeFont trueTypeFont ? trueTypeFont.GetLineHeight(fontSize) : font.Height;

            Color border = Focused ? FocusBorderColor : BorderColor;

            if (_boxCache == null ||
                _lastFocused != Focused ||
                _lastWidth != Width ||
                _lastHeight != Height)
            {
                RebuildBoxCache(border);
            }

            if (_boxCache != null)
                canvas.DrawCanvas(_boxCache, X, Y);

            bool hasSel = HasSelection;
            int selMin = hasSel ? SelectionMin : -1;
            int selMax = hasSel ? SelectionMax : -1;

            int currX = X + Padding;
            int currY = Y + Padding;
            int maxRight = X + Width - Padding;
            int maxBottom = Y + Height - Padding - charHeight;

            int caretDrawX = currX;
            int caretDrawY = currY;
            bool caretPlaced = false;

            for (int i = 0; i <= Text.Length; i++)
            {
                if (i == CaretIndex && !caretPlaced)
                {
                    caretDrawX = currX;
                    caretDrawY = currY;
                    caretPlaced = true;
                }

                if (i == Text.Length) break;

                char c = Text[i];

                if (c == '\n')
                {
                    if (hasSel && i >= selMin && i < selMax)
                        canvas.DrawFilledRectangle(SelectionColor, currX, currY, Math.Max(6, GetCharacterWidth(font, ' ', fontSize)), charHeight);

                    currX = X + Padding;
                    currY += charHeight;

                    if (currY > maxBottom) break;
                    continue;
                }

                int charWidth = GetCharacterWidth(font, c, fontSize);

                if (currX + charWidth > maxRight)
                {
                    currX = X + Padding;
                    currY += charHeight;

                    if (i == CaretIndex)
                    {
                        caretDrawX = currX;
                        caretDrawY = currY;
                        caretPlaced = true;
                    }

                    if (currY > maxBottom) break;
                }

                bool isSelected = hasSel && i >= selMin && i < selMax;
                if (isSelected)
                    canvas.DrawFilledRectangle(SelectionColor, currX, currY, charWidth, charHeight);

                Color drawColor = isSelected ? SelectedTextColor : TextColor;
                if (font is TrueTypeFont ttf)
                    canvas.DrawString(c.ToString(), ttf, fontSize, drawColor, currX, currY);
                else
                    canvas.DrawString(c.ToString(), font, drawColor, currX, currY);

                currX += charWidth;
            }

            if (Focused && !hasSel && DateTime.Now.Second % 2 == 0 && caretDrawY <= maxBottom && caretDrawX <= maxRight)
            {
                canvas.DrawLine(CursorColor, caretDrawX, caretDrawY + 1, caretDrawX, caretDrawY + charHeight - 2);
            }
        }

        public override void Click()
        {
            Focused = true;
            CaretIndex = Math.Clamp(CaretIndex, 0, (Text ?? "").Length);
        }

        public void MouseClick(int mouseX, int mouseY)
        {
            Focused = true;
            int idx = HitTestCharIndex(mouseX, mouseY);
            CaretIndex = idx;
            ClearSelection();
        }

        public void KeyPressed(KeyEvent keyEvent)
        {
            if (!Focused) return;

            Text ??= "";
            CaretIndex = Math.Clamp(CaretIndex, 0, Text.Length);

            if (keyEvent.Key == Key.Backspace)
            {
                if (DeleteSelectionIfAny())
                    return;

                if (CaretIndex > 0)
                {
                    Text = Text.Remove(CaretIndex - 1, 1);
                    CaretIndex--;
                }
            }
            else if (keyEvent.Key == Key.Enter)
            {
                DeleteSelectionIfAny();
                if (Text.Length < MaxLength)
                {
                    Text = Text.Insert(CaretIndex, "\n");
                    CaretIndex++;
                }
            }
            else if (keyEvent.KeyChar != '\0' && Text.Length < MaxLength)
            {
                DeleteSelectionIfAny();
                if (Text.Length < MaxLength)
                {
                    Text = Text.Insert(CaretIndex, keyEvent.KeyChar.ToString());
                    CaretIndex++;
                }
            }
        }
    }
}