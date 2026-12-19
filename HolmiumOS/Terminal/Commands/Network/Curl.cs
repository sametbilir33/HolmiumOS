using HolmiumOS.Network.HTTP;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.Network
{
    public sealed class Curl : ICommand
    {
        public string Name => "curl";
        public string Description => "HTTP isteği gönderir ve yanıtı standart çıktıya yazar.";

        public int Execute(CommandContext context, string[] args)
        {
            bool head = false;
            string? output = null;
            string? url = null;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-I":
                    case "--head":
                        head = true;
                        break;

                    case "-s":
                    case "--silent":
                        break;

                    case "-o":
                    case "--output":
                        if (++i >= args.Length)
                        {
                            context.WriteError("curl: output file required.\n");
                            return 2;
                        }
                        output = args[i];
                        break;

                    case "--":
                        if (++i < args.Length)
                            url = args[i];
                        break;

                    default:
                        if (args[i].StartsWith("-"))
                        {
                            context.WriteError("curl: unknown option: " + args[i] + "\n");
                            return 2;
                        }

                        url = args[i];
                        break;
                }
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                context.WriteError("Usage: curl [-I] [-o file] URL\n");
                return 2;
            }

            if (!HolmiumOS.Network.NetworkManager.IsConnected)
            {
                context.WriteError("curl: network is unavailable.\n");
                return 7;
            }

            try
            {
                HTTPClient client = new HTTPClient(url) { TimeoutSeconds = 30 };
                HTTPResponse response = head ? client.Head() : client.Get();

                if (head)
                {
                    context.Write("HTTP " + response.StatusCode + " " + response.StatusText + "\n");

                    foreach (var header in response.Headers)
                        context.Write(header.Key + ": " + header.Value + "\n");

                    return 0;
                }

                if (output != null)
                {
                    using Stream stream = FileSystemManager.OpenStream(output, FileMode.Create, FileAccess.Write, context.WorkingDirectory);
                    stream.Write(response.Body, 0, response.Body.Length);
                    stream.Flush();
                }
                else
                {
                    context.StandardOutput.Write(response.Body, 0, response.Body.Length);
                    context.StandardOutput.Flush();
                }

                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("curl: " + ex.Message + "\n");
                return 7;
            }
        }
    }
}