using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace HolmiumOS.GUI.Controls
{
    public class ToggleSwitch : Control
    {
        public string Text;
        public bool IsOn { get; set; } = false;
        public Action<bool>? OnToggled;

        private const int TrackWidth = 44;
        private const int TrackHeight = 24;
        private const int ThumbMargin = 3;
        private const int LabelGap = 10;

        private static readonly Color TrackOff = Color.FromArgb(54, 54, 62);
        private static readonly Color TrackOffHover = Color.FromArgb(68, 68, 78);
        private static readonly Color TrackOffPressed = Color.FromArgb(42, 42, 49);
        private static readonly Color TrackOnHover = Color.FromArgb(94, 170, 246);
        private static readonly Color TrackOnPressed = Color.FromArgb(60, 138, 218);
        private static readonly Color ThumbColor = Color.FromArgb(250, 250, 252);

        private Canvas? _switchCache;
        private bool _lastIsOn;
        private bool _lastHovered;
        private bool _lastPressed;

        public ToggleSwitch(string text, int x, int y, int width = 180, int height = 32)
            : base(x, y, width, height)
        {
            Text = text ?? "";
        }

        public override void Invalidate()
        {
            _lastIsOn = !IsOn; // Force switch cache rebuild on next draw
            base.Invalidate();
        }

        private void RebuildSwitchCache(Color trackFill, Color trackBorder)
        {
            if (_switchCache == null || _switchCache.Width != TrackWidth || _switchCache.Height != TrackHeight)
                _switchCache = new Canvas(TrackWidth, TrackHeight);

            _switchCache.Clear(Color.Transparent);

            float trackRadius = TrackHeight / 2f;
            ControlVisuals.FillRoundedRectAA(_switchCache, trackFill, 0, 0, TrackWidth, TrackHeight, trackRadius);
            ControlVisuals.DrawRoundedOutlineAA(_switchCache, trackBorder, 0, 0, TrackWidth, TrackHeight, trackRadius);

            int thumbDiameter = TrackHeight - ThumbMargin * 2;
            float thumbRadius = thumbDiameter / 2f;
            int thumbX = IsOn
                ? TrackWidth - ThumbMargin - thumbDiameter
                : ThumbMargin;
            int thumbY = ThumbMargin;

            ControlVisuals.FillRoundedRectAA(_switchCache, ThumbColor, thumbX, thumbY, thumbDiameter, thumbDiameter, thumbRadius);

            _lastIsOn = IsOn;
            _lastHovered = Hovered;
            _lastPressed = Pressed;
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null) return;

            Color trackFill;
            Color trackBorder;

            if (IsOn)
            {
                trackFill = Pressed
                    ? TrackOnPressed
                    : Hovered
                        ? TrackOnHover
                        : ControlVisuals.Accent;
                trackBorder = trackFill;
            }
            else
            {
                trackFill = Pressed
                    ? TrackOffPressed
                    : Hovered
                        ? TrackOffHover
                        : TrackOff;
                trackBorder = Hovered ? ControlVisuals.SurfaceHover : ControlVisuals.Border;
            }

            if (_switchCache == null ||
                _lastIsOn != IsOn ||
                _lastHovered != Hovered ||
                _lastPressed != Pressed)
            {
                RebuildSwitchCache(trackFill, trackBorder);
            }

            int switchY = Y + (Height - TrackHeight) / 2;
            if (_switchCache != null)
                canvas.DrawCanvas(_switchCache, X, switchY);

            if (!string.IsNullOrEmpty(Text))
            {
                int textX = X + TrackWidth + LabelGap;
                int availableWidth = Math.Max(0, (X + Width) - textX);
                string label = ControlVisuals.Ellipsis(Text, availableWidth);
                int textHeight = ControlVisuals.TextHeight();
                int textY = Y + (Height - textHeight) / 2;

                ControlVisuals.TextAt(canvas, label, ControlVisuals.Text, textX, textY);
            }
        }

        public override void Click()
        {
            Focused = true;
            IsOn = !IsOn;
            Invalidate();
            OnToggled?.Invoke(IsOn);
        }
    }
}