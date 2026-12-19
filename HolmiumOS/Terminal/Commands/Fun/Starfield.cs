using HolmiumOS.Terminal;

namespace HolmiumOS.Terminal.Commands.Fun
{
    public sealed class Starfield : ICommand
    {
        public string Name => "starfield";
        public string Description => "3D yıldız alanı animasyonu.";

        private sealed class Star
        {
            public double X;
            public double Y;
            public double Z;
            public char Character;
        }

        public int Execute(CommandContext context, string[] args)
        {
            TerminalSession? session = context.Session;

            if (session == null)
            {
                context.WriteError("starfield: terminal session unavailable.\n");
                return 1;
            }

            if (args.Length > 0 && (args[0] == "-h" || args[0] == "--help"))
            {
                context.Write("Usage: starfield\n");
                context.Write("3D flying starfield animation. Press Ctrl+C to stop.\n");
                return 0;
            }

            int width = session.Buffer.Width;
            int height = session.Buffer.Height;

            if (width <= 0 || height <= 0)
                return 1;

            int centerX = width / 2;
            int centerY = height / 2;
            int starCount = Math.Max(20, Math.Min(150, width * height / 12));
            double maxDepth = 100;
            Random random = new Random();

            Star[] stars = new Star[starCount];

            for (int i = 0; i < stars.Length; i++)
            {
                stars[i] = new Star();
                ResetStar(stars[i], random, maxDepth);
            }

            char[,] frame = new char[height, width];
            TerminalColor[,] colors = new TerminalColor[height, width];

            TerminalColor oldForeground = session.ForegroundColor;
            TerminalColor oldBackground = session.BackgroundColor;

            try
            {
                session.BackgroundColor = TerminalColor.Black;
                session.Clear();

                while (true)
                {
                    context.ThrowIfCancellationRequested();

                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            frame[y, x] = ' ';
                            colors[y, x] = TerminalColor.Black;
                        }
                    }

                    foreach (Star star in stars)
                    {
                        star.Z -= 0.7;

                        if (star.Z <= 1)
                            ResetStar(star, random, maxDepth);

                        double perspective = 20.0 / star.Z;
                        int screenX = centerX + (int)(star.X * perspective);
                        int screenY = centerY + (int)(star.Y * perspective);

                        if (screenX < 0 || screenX >= width || screenY < 0 || screenY >= height)
                        {
                            ResetStar(star, random, maxDepth);
                            continue;
                        }

                        double brightness = 1.0 - star.Z / maxDepth;

                        TerminalColor color;
                        char character;

                        if (brightness > 0.8)
                        {
                            color = TerminalColor.White;
                            character = '*';
                        }
                        else if (brightness > 0.55)
                        {
                            color = TerminalColor.Gray;
                            character = '+';
                        }
                        else if (brightness > 0.3)
                        {
                            color = TerminalColor.DarkGray;
                            character = '.';
                        }
                        else
                        {
                            color = TerminalColor.DarkBlue;
                            character = '.';
                        }

                        frame[screenY, screenX] = character;
                        colors[screenY, screenX] = color;
                    }

                    session.DrawFrame(frame, colors);
                    Thread.Sleep(40);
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

        private static void ResetStar(Star star, Random random, double maxDepth)
        {
            star.X = random.NextDouble() * 2.0 - 1.0;
            star.Y = random.NextDouble() * 2.0 - 1.0;
            star.Z = random.NextDouble() * maxDepth;
            star.Character = '.';
        }
    }
}