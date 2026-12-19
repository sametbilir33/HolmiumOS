namespace HolmiumOS.Terminal.Shell
{
    public static class ShellRunner
    {

        public static async Task<int> ExecuteAsync(ShellNode node, Executor executor, TerminalSession session, Stream input, Stream output, Stream error, CancellationToken cancellationToken = default)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (executor == null) throw new ArgumentNullException(nameof(executor));
            if (session == null) throw new ArgumentNullException(nameof(session));

            session.CancellationToken.ThrowIfCancellationRequested();
            cancellationToken.ThrowIfCancellationRequested();
            await HereDocumentReader.CollectAsync(node, session.Input, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            session.CancellationToken.ThrowIfCancellationRequested();

            TaskCompletionSource<int> completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            Thread worker = new Thread(() =>
            {
                try
                {
                    completion.TrySetResult(executor.Execute(node, input, output, error, session, cancellationToken));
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