using System.Diagnostics;
using System.Globalization;
using System.Text;
using HolmiumOS.Network;

namespace HolmiumOS.Terminal.Commands.Network
{
    public sealed class Ping : ICommand
    {
        public string Name => "ping";
        public string Description => "Bir ana bilgisayara ICMP Echo isteği gönderir.";

        public int Execute(CommandContext context, string[] args)
        {
            int count = 0;
            int interval = 1;
            int timeout = 5;
            string? host = null;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-c":
                        if (++i >= args.Length || !int.TryParse(args[i], out count) || count <= 0)
                        {
                            context.WriteError("ping: invalid packet count.\n");
                            return 2;
                        }
                        break;

                    case "-i":
                        if (++i >= args.Length || !int.TryParse(args[i], out interval) || interval <= 0)
                        {
                            context.WriteError("ping: invalid interval.\n");
                            return 2;
                        }
                        break;

                    case "-W":
                        if (++i >= args.Length || !int.TryParse(args[i], out timeout) || timeout <= 0)
                        {
                            context.WriteError("ping: invalid timeout.\n");
                            return 2;
                        }
                        break;

                    case "--":
                        if (++i < args.Length)
                            host = args[i];
                        break;

                    default:
                        if (args[i].StartsWith("-"))
                        {
                            context.WriteError("ping: unknown option: " + args[i] + "\n");
                            return 2;
                        }

                        host = args[i];
                        break;
                }
            }

            if (string.IsNullOrWhiteSpace(host))
            {
                context.WriteError("Usage: ping [-c count] [-i interval] [-W timeout] destination\n");
                return 2;
            }

            if (!NetworkManager.IsConnected)
            {
                context.WriteError("ping: network is unavailable.\n");
                return 1;
            }

            var address = NetworkManager.Resolve(host);

            if (address == null)
            {
                context.WriteError("ping: unknown host " + host + "\n");
                return 1;
            }

            context.Write("PING " + host + " (" + address + ")\n");

            int transmitted = 0;
            int received = 0;
            long minimum = long.MaxValue;
            long maximum = 0;
            long total = 0;
            bool interrupted = false;

            try
            {
                while (count == 0 || transmitted < count)
                {
                    context.ThrowIfCancellationRequested();

                    Stopwatch stopwatch = Stopwatch.StartNew();
                    transmitted++;

                    int elapsed = NetworkManager.Ping(address, timeout * 1000);

                    context.ThrowIfCancellationRequested();

                    if (elapsed >= 0)
                    {
                        received++;
                        minimum = Math.Min(minimum, elapsed);
                        maximum = Math.Max(maximum, elapsed);
                        total += elapsed;

                        context.Write("Reply from " + address + ": icmp_seq=" + transmitted + " time=" + elapsed + " ms\n");
                    }

                    if (count != 0 && transmitted >= count)
                        break;

                    int remaining = interval * 1000 - (int)stopwatch.ElapsedMilliseconds;

                    while (remaining > 0)
                    {
                        context.ThrowIfCancellationRequested();
                        int wait = Math.Min(remaining, 50);
                        Thread.Sleep(wait);
                        remaining -= wait;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                interrupted = true;
            }

            WriteSummary(context.StandardOutput, host, transmitted, received, minimum, maximum, total);

            return interrupted ? 130 : received == transmitted ? 0 : 1;
        }

        private static void WriteSummary(Stream output, string host, int transmitted, int received, long minimum, long maximum, long total)
        {
            int lost = transmitted - received;
            double loss = transmitted == 0 ? 0 : lost * 100.0 / transmitted;

            Write(output, "\n--- " + host + " ping statistics ---\n");
            Write(output, transmitted + " packets transmitted, " + received + " received, " + loss.ToString("0.0", CultureInfo.InvariantCulture) + "% packet loss\n");

            if (received > 0)
            {
                double average = (double)total / received;
                Write(output, "rtt min/avg/max = " + minimum + "/" + average.ToString("0.00", CultureInfo.InvariantCulture) + "/" + maximum + " ms\n");
            }
        }

        private static void Write(Stream output, string value)
        {
            byte[] data = Encoding.UTF8.GetBytes(value);
            output.Write(data, 0, data.Length);
            output.Flush();
        }
    }
}