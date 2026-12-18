using System;
using System.IO;

namespace HolmiumOS.Terminal.Commands
{
    public sealed class CommandContext
    {
        public Stream StandardInput { get; }
        public Stream StandardOutput { get; }
        public Stream StandardError { get; }

        public CommandContext(Stream standardInput, Stream standardOutput, Stream standardError)
        {
            StandardInput = standardInput ?? throw new ArgumentNullException(nameof(standardInput));
            StandardOutput = standardOutput ?? throw new ArgumentNullException(nameof(standardOutput));
            StandardError = standardError ?? throw new ArgumentNullException(nameof(standardError));
        }
    }
}