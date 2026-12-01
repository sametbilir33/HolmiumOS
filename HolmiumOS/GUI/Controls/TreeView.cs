using System;
using System.Collections.Generic;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace HolmiumOS.GUI.Controls
{
    public class TreeNode
    {
        public string Text { get; set; }
        public int Depth { get; set; }
        public bool Expanded { get; set; } = true;

        public TreeNode(string text, int depth = 0)
        {
            Text = text ?? "";
            Depth = depth;
        }
    }

    public class TreeView : Control
    {
        private const int RowHeight = 27;

        private int _lastContentSignature;
        private int _lastSelectedIndex = -1;
        private bool _lastFocused;

        public List<TreeNode> Nodes { get; } = new List<TreeNode>();
        public int SelectedIndex { get; private set; } = -1;
        public Action<int, TreeNode>? OnSelectedIndexChanged;

        public TreeView(int x, int y, int width, int height) : base(x, y, width, height) { }

        public void AddNode(string text, int depth = 0)
        {
            Nodes.Add(new TreeNode(text, depth));
            Invalidate();
        }

        public override void Click()
        {
            ClickAt((int)MouseManager.X, (int)MouseManager.Y);
        }

        public override void ClickAt(int mouseX, int mouseY)
        {
            int rowOffset = mouseY - Y - 5;
            if (rowOffset < 0)
                return;

            int index = rowOffset / RowHeight;
            if (index >= Nodes.Count || index >= Math.Max(0, (Height - 10) / RowHeight))
                return;

            if (SelectedIndex != index)
            {
                SelectedIndex = index;
                Invalidate();
            }
            OnSelectedIndexChanged?.Invoke(index, Nodes[index]);
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible) return;

            int contentSignature = GetContentSignature();
            bool cacheNeedsRebuild = _cache == null ||
                                     _cache.Width != Math.Max(1, Width) ||
                                     _cache.Height != Math.Max(1, Height) ||
                                     _cacheDirty ||
                                     _lastContentSignature != contentSignature ||
                                     _lastSelectedIndex != SelectedIndex ||
                                     _lastFocused != Focused;
            if (cacheNeedsRebuild)
            {
                RebuildCache(contentSignature);
            }

            canvas.DrawCanvas(_cache!, X, Y);
        }

        private void RebuildCache(int contentSignature)
        {
            Canvas cache = EnsureCache(Width, Height);
            ControlVisuals.BoxCached(
                cache,
                0,
                0,
                Width,
                Height,
                ControlVisuals.Surface,
                Focused ? ControlVisuals.Accent : ControlVisuals.Border,
                8f);

            int visibleRows = Math.Max(0, (Height - 10) / RowHeight);
            for (int i = 0; i < Nodes.Count && i < visibleRows; i++)
            {
                int rowY = 5 + i * RowHeight;
                TreeNode node = Nodes[i];
                if (i == SelectedIndex)
                    ControlVisuals.FillRoundedRectAA(cache, ControlVisuals.AccentSoft, 4, rowY, Width - 8, 23, 5f);

                int textX = 10 + node.Depth * 16;
                if (node.Depth == 0)
                {
                    cache.DrawLine(ControlVisuals.Muted, textX, rowY + 9, textX + 6, rowY + 12);
                    cache.DrawLine(ControlVisuals.Muted, textX + 6, rowY + 12, textX, rowY + 15);
                    textX += 12;
                }

                int availableWidth = Width - textX - 10;
                if (availableWidth > 0)
                {
                    ControlVisuals.TextAt(cache, ControlVisuals.Ellipsis(node.Text, availableWidth),
                        i == SelectedIndex ? ControlVisuals.Text : ControlVisuals.Muted, textX, rowY + 4);
                }
            }

            _lastContentSignature = contentSignature;
            _lastSelectedIndex = SelectedIndex;
            _lastFocused = Focused;
            _cacheDirty = false;
        }

        private int GetContentSignature()
        {
            unchecked
            {
                int signature = 17;
                foreach (TreeNode node in Nodes)
                {
                    signature = signature * 31 + (node.Text?.GetHashCode() ?? 0);
                    signature = signature * 31 + node.Depth;
                }
                return signature;
            }
        }
    }
}
