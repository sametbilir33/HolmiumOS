using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class CheckBox : Control
    {
        public string Text;
        public bool Checked { get; set; } = false;
        public global::System.Action<bool>? OnCheckedChanged;

        private const int BoxSize = 20;
        private const float CornerRadius = 5f;
        private const int LabelGap = 10;

        private static readonly Color BackgroundColor = Color.FromArgb(42, 42, 46);
        private static readonly Color BorderColor = Color.FromArgb(100, 100, 106);
        private static readonly Color HoverColor = Color.FromArgb(58, 58, 63);
        private static readonly Color PressedColor = Color.FromArgb(35, 35, 39);
        private static readonly Color AccentColor = Color.FromArgb(53, 132, 228);
        private static readonly Color AccentHoverColor = Color.FromArgb(68, 145, 235);
        private static readonly Color CheckColor = Color.FromArgb(255, 255, 255);

        private Canvas? _boxCache;
        private bool _lastChecked;
        private bool _lastHovered;
        private bool _lastPressed;

        public CheckBox(string text, int x, int y) : base(x, y, 150, 32)
        {
            Text = text ?? "";
        }

        public override void Invalidate()
        {
            _lastChecked = !Checked;
            base.Invalidate();
        }

        private void RebuildBoxCache(Color background, Color border)
        {
            if (_boxCache == null)
                _boxCache = new Canvas(BoxSize, BoxSize);

            _boxCache.Clear(Color.Transparent);

            ControlVisuals.FillRoundedRectAA(_boxCache, background, 0, 0, BoxSize, BoxSize, CornerRadius);
            ControlVisuals.DrawRoundedOutlineAA(_boxCache, border, 0, 0, BoxSize, BoxSize, CornerRadius);

            if (Checked)
            {
                _boxCache.DrawLine(CheckColor, 5, 9, 8, 12);
                _boxCache.DrawLine(CheckColor, 5, 10, 8, 13);
                _boxCache.DrawLine(CheckColor, 8, 12, 15, 5);
                _boxCache.DrawLine(CheckColor, 8, 13, 15, 6);
            }

            _lastChecked = Checked;
            _lastHovered = Hovered;
            _lastPressed = Pressed;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null) return;

            Color background = BackgroundColor;
            Color border = BorderColor;

            if (Pressed)
                background = PressedColor;
            else if (Hovered)
                background = HoverColor;

            if (Checked)
            {
                background = Hovered ? AccentHoverColor : AccentColor;
                border = background;
            }

            if (_boxCache == null ||
                _lastChecked != Checked ||
                _lastHovered != Hovered ||
                _lastPressed != Pressed)
            {
                RebuildBoxCache(background, border);
            }

            int boxY = Y + (Height - BoxSize) / 2;
            if (_boxCache != null)
                canvas.DrawCanvas(_boxCache, X, boxY);

            string label = Text ?? "";
            int textX = X + BoxSize + LabelGap;
            int textHeight = ControlVisuals.TextHeight();
            int textY = Y + (Height - textHeight) / 2;

            ControlVisuals.TextAt(canvas, label, ControlVisuals.Text, textX, textY);
        }

        public override void Click()
        {
            Focused = true;
            Checked = !Checked;
            Invalidate();
            OnCheckedChanged?.Invoke(Checked);
        }
    }
}