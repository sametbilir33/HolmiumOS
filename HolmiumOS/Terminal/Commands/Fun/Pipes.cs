using HolmiumOS.Terminal;
using System;
using System.Threading;

namespace HolmiumOS.Terminal.Commands.Fun
{
    public sealed class Pipes : ICommand
    {
        public string Name => "pipes";
        public string Description => "Animasyonlu, renkli borular ekran koruyucusu.";

        private sealed class Pipe
        {
            public int X;
            public int Y;
            public int Direction;
            public TerminalColor Color;
            public bool Active;
        }

        private static readonly int[] DX = { 0, 1, 0, -1 };
        private static readonly int[] DY = { -1, 0, 1, 0 };

        private static readonly TerminalColor[] PipeColors =
        {
            TerminalColor.Green,
            TerminalColor.Cyan,
            TerminalColor.Magenta,
            TerminalColor.Yellow,
            TerminalColor.Red,
            TerminalColor.Blue,
            TerminalColor.White
        };

        public int Execute(CommandContext context, string[] args)
        {
            TerminalSession? session = context.Session;

            if (session == null)
            {
                context.WriteError("pipes: terminal session unavailable.\n");
                return 1;
            }

            if (args.Length > 0 && (args[0] == "-h" || args[0] == "--help"))
            {
                context.Write("Usage: pipes\n");
                context.Write("Animated colorful pipes screensaver. Press Ctrl+C to stop.\n");
                return 0;
            }

            int width = session.Buffer.Width;
            int height = session.Buffer.Height;

            if (width < 3 || height < 3)
            {
                context.WriteError("pipes: terminal is too small.\n");
                return 1;
            }

            Random random = new Random();
            int pipeCount = Math.Max(2, Math.Min(8, width / 12));

            Pipe[] pipes = new Pipe[pipeCount];

            for (int i = 0; i < pipes.Length; i++)
            {
                pipes[i] = new Pipe { Color = PipeColors[random.Next(PipeColors.Length)] };
            }

            char[,] frame = new char[height, width];
            TerminalColor[,] colors = new TerminalColor[height, width];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    frame[y, x] = ' ';
                    colors[y, x] = TerminalColor.Black;
                }
            }

            TerminalColor oldForeground = session.ForegroundColor;
            TerminalColor oldBackground = session.BackgroundColor;

            try
            {
                session.BackgroundColor = TerminalColor.Black;
                session.Clear();

                foreach (Pipe pipe in pipes)
                    SpawnPipe(pipe, frame, colors, random, width, height);

                while (true)
                {
                    context.ThrowIfCancellationRequested();

                    foreach (Pipe pipe in pipes)
                    {
                        if (!pipe.Active)
                        {
                            SpawnPipe(pipe, frame, colors, random, width, height);
                            continue;
                        }

                        int[] choices =
                        {
                            pipe.Direction,
                            (pipe.Direction + 1) % 4,
                            (pipe.Direction + 3) % 4
                        };

                        int[] valid = new int[3];
                        int validCount = 0;

                        foreach (int direction in choices)
                        {
                            int nextX = pipe.X + DX[direction];
                            int nextY = pipe.Y + DY[direction];

                            if (nextX < 0 || nextX >= width || nextY < 0 || nextY >= height)
                                continue;

                            if (frame[nextY, nextX] != ' ')
                                continue;

                            valid[validCount++] = direction;
                        }

                        if (validCount == 0)
                        {
                            pipe.Active = false;
                            continue;
                        }

                        int nextDirection = valid[random.Next(validCount)];

                        frame[pipe.Y, pipe.X] = GetCorner(pipe.Direction, nextDirection);
                        colors[pipe.Y, pipe.X] = pipe.Color;

                        pipe.X += DX[nextDirection];
                        pipe.Y += DY[nextDirection];
                        pipe.Direction = nextDirection;

                        frame[pipe.Y, pipe.X] = nextDirection % 2 == 0 ? '|' : '-';
                        colors[pipe.Y, pipe.X] = pipe.Color;
                    }

                    session.DrawFrame(frame, colors);

                    int remaining = 70;
                    while (remaining > 0)
                    {
                        context.ThrowIfCancellationRequested();
                        int wait = Math.Min(remaining, 10);
                        Thread.Sleep(wait);
                        remaining -= wait;
                    }
                }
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

        private static void SpawnPipe(Pipe pipe, char[,] frame, TerminalColor[,] colors, Random random, int width, int height)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int side = random.Next(4);

                switch (side)
                {
                    case 0:
                        pipe.X = random.Next(width);
                        pipe.Y = 0;
                        pipe.Direction = 2;
                        break;

                    case 1:
                        pipe.X = width - 1;
                        pipe.Y = random.Next(height);
                        pipe.Direction = 3;
                        break;

                    case 2:
                        pipe.X = random.Next(width);
                        pipe.Y = height - 1;
                        pipe.Direction = 0;
                        break;

                    default:
                        pipe.X = 0;
                        pipe.Y = random.Next(height);
                        pipe.Direction = 1;
                        break;
                }

                if (frame[pipe.Y, pipe.X] != ' ')
                    continue;

                pipe.Color = PipeColors[random.Next(PipeColors.Length)];
                pipe.Active = true;

                frame[pipe.Y, pipe.X] = pipe.Direction % 2 == 0 ? '|' : '-';
                colors[pipe.Y, pipe.X] = pipe.Color;
                return;
            }

            pipe.Active = false;
        }

        private static char GetCorner(int incoming, int outgoing)
        {
            bool up = incoming == 2 || outgoing == 0;
            bool right = incoming == 3 || outgoing == 1;
            bool down = incoming == 0 || outgoing == 2;
            bool left = incoming == 1 || outgoing == 3;

            if (up && right) return '└';
            if (up && left) return '┘';
            if (down && right) return '┌';
            if (down && left) return '┐';
            if (up || down) return '│';
            return '─';
        }
    }
}