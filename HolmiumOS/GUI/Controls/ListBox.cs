using System;
using System.Collections.Generic;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;

namespace HolmiumOS.GUI.Controls
{
    public class ListBox : Control
    {
        private readonly List<string> items = new List<string>();

        public IReadOnlyList<string> Items => items;
        public int SelectedIndex { get; private set; } = -1;
        public Action<int, string>? OnSelectedIndexChanged;

        private const int ItemHeight = 36;
        private const float CornerRadius = 8f;
        private const float ItemRadius = 5f;

        private static readonly Color BackgroundColor = Color.FromArgb(38, 38, 42);
        private static readonly Color BorderColor = Color.FromArgb(85, 85, 94);
        private static readonly Color ActiveBorderColor = Color.FromArgb(96, 205, 255);
        private static readonly Color SelectedColor = Color.FromArgb(53, 132, 228);
        private static readonly Color White = Color.FromArgb(255, 255, 255);

        private Canvas? _boxCache;
        private int _lastWidth;
        private int _lastHeight;
        private int _lastSelectedIndex = -2;
        private int _lastItemCount = -1;
        private bool _lastFocused;

        public ListBox(int x, int y, int width, int height) : base(x, y, width, height)
        {
            _lastWidth = width;
            _lastHeight = height;
        }

        private void RebuildCache()
        {
            if (_boxCache == null || _boxCache.Width != Width || _boxCache.Height != Height)
                _boxCache = new Canvas(Width, Height);

            _boxCache.Clear(Color.Transparent);

            float effRadius = Math.Min(CornerRadius, Math.Min(Width, Height) / 2f);
            Color borderColor = Focused ? ActiveBorderColor : BorderColor;

            ControlVisuals.FillRoundedRectAA(_boxCache, BackgroundColor, 0, 0, Width, Height, effRadius);

            int visibleCount = (Height - 4) / ItemHeight;
            int textHeight = ControlVisuals.TextHeight();

            for (int i = 0; i < visibleCount && i < items.Count; i++)
            {
                int itemY = 2 + i * ItemHeight;
                bool selected = i == SelectedIndex;

                if (selected)
                {
                    int pillW = Math.Max(0, Width - 6);
                    int pillH = Math.Min(ItemHeight, Height - itemY - 2);
                    if (pillW > 0 && pillH > 0)
                        ControlVisuals.FillRoundedRectAA(_boxCache, SelectedColor, 3, itemY, pillW, pillH, Math.Min(ItemRadius, pillH / 2f));
                }

                Color textColor = selected ? White : ControlVisuals.Text;
                int textY = itemY + (ItemHeight - textHeight) / 2;
                string label = items[i] ?? "";

                ControlVisuals.TextAt(_boxCache, label, textColor, 10, textY);
            }

            ControlVisuals.DrawRoundedOutlineAA(_boxCache, borderColor, 0, 0, Width, Height, effRadius);

            _lastWidth = Width;
            _lastHeight = Height;
            _lastSelectedIndex = SelectedIndex;
            _lastItemCount = items.Count;
            _lastFocused = Focused;
        }

        public void AddItem(string item)
        {
            items.Add(item ?? "");
        }

        public void AddItems(IEnumerable<string> collection)
        {
            if (collection == null) return;

            foreach (var item in collection)
                items.Add(item ?? "");
        }

        public void Clear()
        {
            items.Clear();
            SelectedIndex = -1;
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= items.Count) return;

            items.RemoveAt(index);

            if (SelectedIndex == index)
                SelectedIndex = -1;
            else if (SelectedIndex > index)
                SelectedIndex--;
        }

        public string? GetSelectedItem()
        {
            if (SelectedIndex < 0 || SelectedIndex >= items.Count) return null;
            return items[SelectedIndex];
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible || canvas == null || Width <= 0 || Height <= 0) return;

            if (_boxCache == null ||
                _lastWidth != Width ||
                _lastHeight != Height ||
                _lastSelectedIndex != SelectedIndex ||
                _lastItemCount != items.Count ||
                _lastFocused != Focused)
            {
                RebuildCache();
            }

            if (_boxCache != null)
                canvas.DrawCanvas(_boxCache, X, Y);
        }

        public override void Click()
        {
            Focused = true;
        }

        public void SelectIndex(int index)
        {
            if (index < 0 || index >= items.Count) return;

            SelectedIndex = index;
            Focused = true;
            OnSelectedIndexChanged?.Invoke(index, items[index]);
        }

        public void HandleAbsoluteClick(int absoluteX, int absoluteY, int absoluteListX, int absoluteListY)
        {
            int relativeX = absoluteX - absoluteListX;
            int relativeY = absoluteY - absoluteListY;

            if (relativeX < 0 || relativeX >= Width || relativeY < 0 || relativeY >= Height) return;

            int index = relativeY / ItemHeight;

            if (index < 0 || index >= items.Count) return;

            SelectIndex(index);
        }
    }
}