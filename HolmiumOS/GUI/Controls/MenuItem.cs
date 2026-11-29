namespace HolmiumOS.GUI.Controls
{
    public class MenuItem
    {
        public string Text;
        public string Shortcut = "";
        public Action? OnClick;
        public bool Enabled = true;
        public bool IsSeparator;
        public List<MenuItem> Children = new List<MenuItem>();

        public bool HasChildren => Children.Count > 0;

        public MenuItem(string text, Action? onClick = null, string shortcut = "")
        {
            Text = text ?? "";
            OnClick = onClick;
            Shortcut = shortcut ?? "";
        }

        public static MenuItem Separator() => new MenuItem("") { IsSeparator = true };

        // Zincirleme: new MenuItem("Yapıştır").Add(...).Add(...)
        public MenuItem Add(MenuItem child)
        {
            Children.Add(child);
            return this;
        }
    }
}