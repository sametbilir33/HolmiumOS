namespace HolmiumOS.Terminal
{
    public struct TerminalCell
    {
        public char Character;
        public TerminalColor Foreground;
        public TerminalColor Background;

        public TerminalCell(char character, TerminalColor foreground, TerminalColor background)
        {
            Character = character;
            Foreground = foreground;
            Background = background;
        }

        public static TerminalCell Empty => new TerminalCell(' ', TerminalColor.Gray, TerminalColor.Black);
    }
}