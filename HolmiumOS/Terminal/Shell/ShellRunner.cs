using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using HolmiumOS.Terminal;

namespace HolmiumOS.Terminal.Shell
{
    public static class ShellRunner
    {
        public static async Task<int> ExecuteAsync(ShellNode node, Executor executor, TerminalSession session, Stream input, Stream output, Stream error)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (executor == null) throw new ArgumentNullException(nameof(executor));
            if (session == null) throw new ArgumentNullException(nameof(session));

            await HereDocumentReader.CollectAsync(node, session.Input);

            TaskCompletionSource<int> completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            Thread worker = new Thread(() =>
            {
                try
                {
                    completion.TrySetResult(executor.Execute(node, input, output, error));
                }
                catch (Exception ex)
                {
                    completion.TrySetException(ex);
                }
            });

            worker.Start();
            return await completion.Task;
        }
    }
}