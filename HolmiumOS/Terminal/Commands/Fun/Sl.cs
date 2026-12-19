using HolmiumOS.Terminal;

namespace HolmiumOS.Terminal.Commands.Fun
{
    public sealed class Sl : ICommand
    {
        public string Name => "sl";
        public string Description => "Buharlı bir lokomotif terminalden geçiyor.";

        private static readonly string[] Train =
        {
            "      ====        ________                ",
            "  _D _|  |_______/        \\__I_I_____===__",
            "   |(_)---  |   H\\________/ |   |        ",
            "   /     |  |   H  |  |     |   |        ",
            "  |      |  |   H  |__-------------------",
            "  | ________|___H__/__|_____/[][]~\\_______",
            "  |/ |   |-----------I_____I [][] []  D   ",
        };

        private const int FrameDelay = 45;

        public int Execute(CommandContext context, string[] args)
        {
            TerminalSession? session = context.Session;

            if (session == null)
            {
                context.WriteError("sl: terminal session unavailable.\n");
                return 1;
            }

            if (args.Length > 0 && (args[0] == "-h" || args[0] == "--help"))
            {
                context.Write("Usage: sl\n");
                context.Write("A steam locomotive crosses your terminal.\n");
                return 0;
            }

            int width = session.Buffer.Width;
            int height = session.Buffer.Height;

            if (width <= 0 || height <= 0)
                return 1;

            TerminalColor oldForeground = session.ForegroundColor;
            TerminalColor oldBackground = session.BackgroundColor;

            int trainWidth = 0;
            foreach (string line in Train)
                trainWidth = Math.Max(trainWidth, line.Length);

            int startY = Math.Max(0, (height - Train.Length) / 2);

            try
            {
                session.Clear();
                session.BackgroundColor = TerminalColor.Black;

                for (int offset = -trainWidth; offset < width; offset++)
                {
                    context.ThrowIfCancellationRequested();

                    session.Clear();

                    for (int row = 0; row < Train.Length && startY + row < height; row++)
                    {
                        string line = Train[row];
                        int sourceStart = Math.Max(0, -offset);
                        int destinationStart = Math.Max(0, offset);
                        int count = Math.Min(line.Length - sourceStart, width - destinationStart);

                        if (count <= 0)
                            continue;

                        session.SetCursorPosition(destinationStart, startY + row);
                        session.ForegroundColor = TerminalColor.Gray;
                        session.Write(line.Substring(sourceStart, count));
                    }

                    Thread.Sleep(FrameDelay);
                }

                return 0;
            }
            catch (OperationCanceledException)
            {
                return 130;
            }
            finally
            {
                session.ForegroundColor = oldForeground;
                session.BackgroundColor = oldBackground;

                if (session.IsActive)
                {
                    session.SetCursorPosition(0, height - 1);
                    session.Write("\n");
                }
            }
        }
    }
}