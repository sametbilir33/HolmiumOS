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
            int charHeight = ControlVisuals.TextHeight();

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

            ControlVisuals.FillRoundedRectAA(_boxCache, BackgroundColor, 0, 0, Width, Height, effRadius);
            ControlVisuals.DrawRoundedOutlineAA(_boxCache, border, 0, 0, Width, Height, effRadius);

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
            int charHeight = ControlVisuals.TextHeight();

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