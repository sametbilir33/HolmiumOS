using HolmiumOS.Network.HTTP;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.Network
{
    public sealed class Wget : ICommand
    {
        public string Name => "wget";
        public string Description => "HTTP üzerinden dosya indirir.";

        public int Execute(CommandContext context, string[] args)
        {
            string? url = null;
            string? output = null;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-q" || args[i] == "--quiet")
                    continue;

                if (args[i] == "-O" || args[i] == "--output-document")
                {
                    if (++i >= args.Length)
                    {
                        context.WriteError("wget: output file required.\n");
                        return 2;
                    }

                    output = args[i];
                    continue;
                }

                if (args[i].StartsWith("--output-document="))
                {
                    output = args[i].Substring("--output-document=".Length);
                    continue;
                }

                if (args[i].StartsWith("-"))
                {
                    context.WriteError("wget: unknown option: " + args[i] + "\n");
                    return 2;
                }

                url = args[i];
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                context.WriteError("Usage: wget [-O file] URL\n");
                return 2;
            }

            if (!HolmiumOS.Network.NetworkManager.IsConnected)
            {
                context.WriteError("wget: network is unavailable.\n");
                return 4;
            }

            try
            {
                HTTPClient client = new HTTPClient(url) { TimeoutSeconds = 30 };
                HTTPResponse response = client.Get();

                if (response.StatusCode < 200 || response.StatusCode >= 300)
                {
                    context.WriteError("wget: server returned HTTP " + response.StatusCode + "\n");
                    return 8;
                }

                if (string.IsNullOrWhiteSpace(output))
                {
                    HolmiumOS.Network.URL parsed = new HolmiumOS.Network.URL(url);
                    string path = parsed.Path;
                    int queryIndex = path.IndexOf('?');

                    if (queryIndex >= 0)
                        path = path.Substring(0, queryIndex);

                    output = global::System.IO.Path.GetFileName(path);

                    if (string.IsNullOrWhiteSpace(output))
                        output = "index.html";
                }

                using (Stream? stream = FileSystemManager.OpenStream(output, FileMode.Create, FileAccess.Write, context.WorkingDirectory))
                {
                    if (stream == null)
                    {
                        context.WriteError("wget: cannot create output file: " + output + "\n");
                        return 3;
                    }

                    stream.Write(response.Body, 0, response.Body.Length);
                    stream.Flush();
                }

                context.Write("Downloaded " + response.Body.Length + " bytes to " + output + "\n");
                return 0;
            }
            catch (Exception ex)
            {
                context.WriteError("wget: " + ex.Message + "\n");
                return 4;
            }
        }
    }
}