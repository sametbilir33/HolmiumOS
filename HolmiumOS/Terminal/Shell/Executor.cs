using System.Text;
using HolmiumOS.System;
using HolmiumOS.Terminal.Commands;

namespace HolmiumOS.Terminal.Shell
{
    public sealed class Executor
    {
        private readonly CommandRegistry _registry;
        private readonly int _pipeCapacity;

        public Executor(CommandRegistry registry, int pipeCapacity = 4096)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            if (pipeCapacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(pipeCapacity));
            _pipeCapacity = pipeCapacity;
        }

        public int Execute(ShellNode node, Stream standardInput, Stream standardOutput, Stream standardError, TerminalSession? session = null, CancellationToken cancellationToken = default)
        {
            if (node == null)
                throw new ArgumentNullException(nameof(node));
            if (standardInput == null || standardOutput == null || standardError == null)
                throw new ArgumentNullException("Shell streams cannot be null.");

            int count = node.Commands.Count;
            if (count == 0)
                return 0;

            ICommand[] commands = new ICommand[count];
            string[][] arguments = new string[count][];
            Stream[] inputs = new Stream[count];
            Stream[] outputs = new Stream[count];
            Stream[] errors = new Stream[count];
            List<Stream>[] ownedStreams = new List<Stream>[count];

            PipeStream[] pipes = new PipeStream[Math.Max(0, count - 1)];
            for (int i = 0; i < pipes.Length; i++)
                pipes[i] = new PipeStream(_pipeCapacity);

            using CancellationTokenRegistration cancellationRegistration = cancellationToken.Register(() =>
            {
                foreach (PipeStream pipe in pipes)
                    pipe.Cancel();
            });

            Thread[] threads = new Thread[count];
            int[] exitCodes = new int[count];

            for (int i = 0; i < count; i++)
            {
                ShellCommandNode commandNode = node.Commands[i];

                if (commandNode.Arguments.Count == 0)
                    throw new FormatException("Missing command name.");

                if (!_registry.TryGet(commandNode.Arguments[0], out ICommand? command) || command == null)
                {
                    WriteError(standardError, $"Unknown command: {commandNode.Arguments[0]}\n");
                    return 127;
                }

                commands[i] = command;
                arguments[i] = commandNode.Arguments.GetRange(1, commandNode.Arguments.Count - 1).ToArray();
                inputs[i] = i == 0 ? standardInput : pipes[i - 1];
                outputs[i] = i == count - 1 ? standardOutput : pipes[i];
                errors[i] = standardError;
                ownedStreams[i] = new List<Stream>();
            }

            string workingDirectory = session?.WorkingDirectory ?? FileSystemManager.CurrentDirectory;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                for (int i = 0; i < count; i++)
                {
                    foreach (ShellRedirection redirection in node.Commands[i].Redirections)
                    {
                        switch (redirection.Type)
                        {
                            case ShellTokenType.RedirectInput:
                                {
                                    Stream stream = OpenRedirection(redirection, FileAccess.Read, workingDirectory);
                                    ownedStreams[i].Add(stream);
                                    inputs[i] = stream;
                                    if (i > 0)
                                        pipes[i - 1].CompleteReading();
                                    break;
                                }
                            case ShellTokenType.RedirectOutput:
                                {
                                    Stream stream = OpenRedirection(redirection, FileAccess.Write, workingDirectory);
                                    ownedStreams[i].Add(stream);
                                    outputs[i] = stream;
                                    break;
                                }
                            case ShellTokenType.RedirectAppend:
                                {
                                    Stream stream = OpenRedirection(redirection, FileAccess.Write, workingDirectory);
                                    ownedStreams[i].Add(stream);
                                    outputs[i] = stream;
                                    break;
                                }
                            case ShellTokenType.RedirectError:
                                {
                                    Stream stream = OpenRedirection(redirection, FileAccess.Write, workingDirectory);
                                    ownedStreams[i].Add(stream);
                                    errors[i] = stream;
                                    break;
                                }
                            case ShellTokenType.RedirectErrorAppend:
                                {
                                    Stream stream = OpenRedirection(redirection, FileAccess.Write, workingDirectory);
                                    ownedStreams[i].Add(stream);
                                    errors[i] = stream;
                                    break;
                                }
                            case ShellTokenType.RedirectErrorToOutput:
                                errors[i] = outputs[i];
                                break;
                            case ShellTokenType.HereDocument:
                                {
                                    byte[] data = Encoding.UTF8.GetBytes(redirection.HereDocumentContent);
                                    MemoryStream stream = new MemoryStream(data, false);
                                    ownedStreams[i].Add(stream);
                                    inputs[i] = stream;
                                    if (i > 0)
                                        pipes[i - 1].CompleteReading();
                                    break;
                                }
                            default:
                                throw new NotSupportedException($"Redirection '{redirection.Type}' is not supported.");
                        }
                    }
                }

                for (int i = 0; i < count; i++)
                {
                    int index = i;
                    Stream input = inputs[index];
                    Stream output = outputs[index];
                    Stream error = errors[index];
                    ICommand command = commands[index];
                    string[] args = arguments[index];
                    PipeStream? inputPipe = index == 0 ? null : pipes[index - 1];
                    PipeStream? outputPipe = index == count - 1 ? null : pipes[index];

                    threads[index] = new Thread(() =>
                    {
                        try
                        {
                            CommandContext context = CreateContext(input, output, error, session, cancellationToken);
                            exitCodes[index] = command.Execute(context, args);
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            exitCodes[index] = 130;
                        }
                        catch (Exception ex)
                        {
                            try { WriteError(error, $"{command.Name}: {ex.Message}\n"); }
                            catch { }
                            exitCodes[index] = 1;
                        }
                        finally
                        {
                            inputPipe?.CompleteReading();
                            outputPipe?.CompleteWriting();
                        }
                    });
                }

                int startedCount = 0;
                Exception? startupException = null;

                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        threads[i].Start();
                        startedCount++;
                    }
                    catch (Exception ex)
                    {
                        startupException = ex;
                        foreach (PipeStream pipe in pipes)
                        {
                            pipe.Cancel();
                            pipe.CompleteReading();
                            pipe.CompleteWriting();
                        }
                        break;
                    }
                }

                for (int i = 0; i < startedCount; i++)
                    threads[i].Join();

                if (startupException != null)
                    throw new InvalidOperationException("Failed to start a pipeline command.", startupException);

                return cancellationToken.IsCancellationRequested ? 130 : exitCodes[count - 1];
            }
            finally
            {
                foreach (List<Stream> streams in ownedStreams)
                {
                    if (streams == null)
                        continue;

                    foreach (Stream stream in streams)
                    {
                        try { stream.Dispose(); }
                        catch { }
                    }
                }

                foreach (PipeStream pipe in pipes)
                    pipe.Dispose();
            }
        }

        private CommandContext CreateContext(Stream input, Stream output, Stream error, TerminalSession? session, CancellationToken cancellationToken = default)
        {
            Func<bool, bool, Task<string>>? readLine = session == null ? null : session.Input.ReadLineAsync;
            return new CommandContext(
                input,
                output,
                error,
                session?.WorkingDirectory ?? FileSystemManager.CurrentDirectory,
                path => { if (session != null) session.WorkingDirectory = path; },
                () => session?.Clear(),
                readLine,
                args => ExecuteNested(args, input, output, error, session, cancellationToken),
                () => session?.Close(),
                cancellationToken,
                session: session,
                environmentVariables: session?.EnvironmentVariables,
                executeShellLine: line => ExecuteShellLine(line, input, output, error, session, cancellationToken));
        }

        public int ExecuteShellLine(string line, Stream input, Stream output, Stream error, TerminalSession? session = null, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(line)) return 0;
            cancellationToken.ThrowIfCancellationRequested();
            Lexer lexer = new Lexer(line, session?.LastExitCode ?? 0);
            List<ShellToken> tokens = lexer.Tokenize();
            if (tokens.Count == 0) return 0;
            ShellNode node = new Parser(tokens).Parse();
            int result = Execute(node, input, output, error, session, cancellationToken);
            if (session != null) session.LastExitCode = result;
            return result;
        }

        private int ExecuteNested(string[] args, Stream input, Stream output, Stream error, TerminalSession? session, CancellationToken cancellationToken = default)
        {
            if (args == null || args.Length == 0)
                return 0;

            if (!_registry.TryGet(args[0], out ICommand? command) || command == null)
            {
                WriteError(error, "Unknown command: " + args[0] + "\n");
                return 127;
            }

            string[] commandArgs = new string[args.Length - 1];
            Array.Copy(args, 1, commandArgs, 0, commandArgs.Length);

            try
            {
                return command.Execute(CreateContext(input, output, error, session, cancellationToken), commandArgs);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                WriteError(error, command.Name + ": " + ex.Message + "\n");
                return 1;
            }
        }

        private static Stream OpenRedirection(ShellRedirection redirection, FileAccess access, string workingDirectory)
        {
            FileMode mode = redirection.Type switch
            {
                ShellTokenType.RedirectInput => FileMode.Open,
                ShellTokenType.RedirectOutput => FileMode.Create,
                ShellTokenType.RedirectAppend => FileMode.Append,
                ShellTokenType.RedirectError => FileMode.Create,
                ShellTokenType.RedirectErrorAppend => FileMode.Append,
                _ => throw new NotSupportedException($"Redirection '{redirection.Type}' is not supported.")
            };

            return FileSystemManager.OpenStream(redirection.Target, mode, access, workingDirectory);
        }

        private static void WriteError(Stream stream, string message)
        {
            byte[] data = Encoding.UTF8.GetBytes(message);
            stream.Write(data, 0, data.Length);
            stream.Flush();
        }
    }
}