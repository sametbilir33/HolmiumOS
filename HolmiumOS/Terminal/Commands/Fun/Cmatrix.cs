using HolmiumOS.Terminal;
using System.Text;

namespace HolmiumOS.Terminal.Commands.Fun
{
    public sealed class Cmatrix : ICommand
    {
        public string Name => "cmatrix";
        public string Description => "Matrix tarzı dijital karakter yağmuru animasyonu.";

        private const string Characters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz@#$%&*+-=<>?";
        private const int DefaultDelay = 80;

        public int Execute(CommandContext context, string[] args)
        {
            TerminalSession? session = context.Session;

            if (session == null)
            {
                context.WriteError("cmatrix: terminal session unavailable.\n");
                return 1;
            }

            int delay = DefaultDelay;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-u" && i + 1 < args.Length)
                {
                    if (!int.TryParse(args[++i], out delay) || delay < 10 || delay > 2000)
                    {
                        context.WriteError("cmatrix: invalid delay (10-2000 ms).\n");
                        return 1;
                    }
                }
                else if (args[i] == "-h" || args[i] == "--help")
                {
                    context.Write("Usage: cmatrix [-u delay]\n");
                    context.Write("  -u delay    Set animation speed in milliseconds.\n");
                    context.Write("  -h          Show this help.\n");
                    return 0;
                }
                else
                {
                    context.WriteError("cmatrix: unknown option: " + args[i] + "\n");
                    return 1;
                }
            }

            int width = session.Buffer.Width;
            int height = session.Buffer.Height;

            if (width <= 0 || height <= 0)
                return 1;

            Random random = new Random();

            int[] drops = new int[width];
            int[] lengths = new int[width];
            int[] speeds = new int[width];
            int[] counters = new int[width];

            for (int x = 0; x < width; x++)
            {
                drops[x] = random.Next(-height, 0);
                lengths[x] = random.Next(4, Math.Max(5, height / 2));
                speeds[x] = random.Next(1, 4);
                counters[x] = random.Next(0, 4);
            }

            char[,] frame = new char[height, width];
            TerminalColor[,] colors = new TerminalColor[height, width];

            TerminalColor previousForeground = session.ForegroundColor;
            TerminalColor previousBackground = session.BackgroundColor;

            session.Clear();
            session.BackgroundColor = TerminalColor.Black;

            try
            {
                while (true)
                {
                    context.ThrowIfCancellationRequested();

                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            frame[y, x] = ' ';
                            colors[y, x] = TerminalColor.DarkGreen;
                        }
                    }

                    for (int x = 0; x < width; x++)
                    {
                        if (drops[x] >= 0 && drops[x] < height)
                        {
                            for (int distance = 0; distance < lengths[x]; distance++)
                            {
                                int y = drops[x] - distance;

                                if (y < 0 || y >= height)
                                    continue;

                                frame[y, x] = Characters[random.Next(Characters.Length)];

                                if (distance == 0)
                                    colors[y, x] = TerminalColor.White;
                                else if (distance < 3)
                                    colors[y, x] = TerminalColor.Green;
                                else
                                    colors[y, x] = TerminalColor.DarkGreen;
                            }
                        }

                        counters[x]++;

                        if (counters[x] >= speeds[x])
                        {
                            drops[x]++;
                            counters[x] = 0;
                        }

                        if (drops[x] - lengths[x] > height)
                        {
                            drops[x] = random.Next(-height, 0);
                            lengths[x] = random.Next(4, Math.Max(5, height / 2));
                            speeds[x] = random.Next(1, 4);
                        }
                    }

                    for (int y = 0; y < height; y++)
                    {
                        context.ThrowIfCancellationRequested();

                        session.SetCursorPosition(0, y);

                        int start = 0;

                        while (start < width)
                        {
                            TerminalColor color = colors[y, start];
                            int end = start + 1;

                            while (end < width && colors[y, end] == color)
                                end++;

                            session.ForegroundColor = color;

                            StringBuilder segment = new StringBuilder(end - start);

                            for (int x = start; x < end; x++)
                                segment.Append(frame[y, x]);

                            session.Write(segment.ToString());

                            start = end;
                        }
                    }

                    int remaining = delay;

                    while (remaining > 0)
                    {
                        context.ThrowIfCancellationRequested();

                        int wait = Math.Min(remaining, 10);
                        Thread.Sleep(wait);
                        remaining -= wait;
                    }
                }
            }
            finally
            {
                session.ForegroundColor = previousForeground;
                session.BackgroundColor = previousBackground;

                if (session.IsActive)
                {
                    session.SetCursorPosition(0, height - 1);
                    session.Write("\n");
                }
            }
        }
    }
}