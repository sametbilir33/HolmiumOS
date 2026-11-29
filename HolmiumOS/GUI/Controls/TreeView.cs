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

        public List<TreeNode> Nodes { get; } = new List<TreeNode>();
        public int SelectedIndex { get; private set; } = -1;
        public Action<int, TreeNode>? OnSelectedIndexChanged;

        public TreeView(int x, int y, int width, int height) : base(x, y, width, height) { }

        public void AddNode(string text, int depth = 0) => Nodes.Add(new TreeNode(text, depth));

        public override void Click()
        {
            int index = ((int)MouseManager.Y - Y - 5) / RowHeight;
            if (index < 0 || index >= Nodes.Count) return;

            SelectedIndex = index;
            OnSelectedIndexChanged?.Invoke(index, Nodes[index]);
        }

        public override void Draw(Canvas canvas)
        {
            if (!Visible) return;
            ControlVisuals.Box(canvas, X, Y, Width, Height, ControlVisuals.Surface);

            for (int i = 0; i < Nodes.Count && 6 + i * RowHeight < Height - 20; i++)
            {
                int rowY = Y + 5 + i * RowHeight;
                TreeNode node = Nodes[i];
                if (i == SelectedIndex)
                    ControlVisuals.FillRoundedRectAA(canvas, ControlVisuals.AccentSoft, X + 4, rowY, Width - 8, 23, 5f);

                int textX = X + 10 + node.Depth * 16;
                if (node.Depth == 0)
                {
                    canvas.DrawLine(ControlVisuals.Muted, textX, rowY + 9, textX + 6, rowY + 12);
                    canvas.DrawLine(ControlVisuals.Muted, textX + 6, rowY + 12, textX, rowY + 15);
                    textX += 12;
                }

                ControlVisuals.TextAt(canvas, node.Text,
                    i == SelectedIndex ? ControlVisuals.Text : ControlVisuals.Muted, textX, rowY + 4);
            }
        }
    }
}
