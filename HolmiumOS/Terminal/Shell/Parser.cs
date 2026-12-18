
using System;
using System.Collections.Generic;

namespace HolmiumOS.Terminal.Shell
{
    public sealed class Parser
    {
        private readonly List<ShellToken> _tokens;
        private int _position;

        public Parser(List<ShellToken> tokens)
        {
            _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        }

        public ShellNode Parse()
        {
            if (_tokens.Count == 0)
                throw new FormatException("Empty command.");

            ShellNode pipeline = new ShellNode();

            while (_position < _tokens.Count)
            {
                pipeline.Commands.Add(ParseCommand());

                if (_position >= _tokens.Count)
                    break;

                if (Current.Type != ShellTokenType.Pipe)
                    throw Error("Expected a pipe operator.");

                _position++;

                if (_position >= _tokens.Count || Current.Type == ShellTokenType.Pipe)
                    throw Error("Missing command after pipe.");
            }

            return pipeline;
        }

        private ShellCommandNode ParseCommand()
        {
            ShellCommandNode command = new ShellCommandNode();

            while (_position < _tokens.Count && Current.Type != ShellTokenType.Pipe)
            {
                ShellToken token = Current;
                _position++;

                if (token.Type == ShellTokenType.Word)
                {
                    command.Arguments.Add(token.Value);
                    continue;
                }

                if (token.Type == ShellTokenType.RedirectErrorToOutput)
                {
                    command.Redirections.Add(new ShellRedirection(token.Type, ""));
                    continue;
                }

                if (token.Type == ShellTokenType.RedirectOutput || token.Type == ShellTokenType.RedirectAppend || token.Type == ShellTokenType.RedirectInput || token.Type == ShellTokenType.HereDocument || token.Type == ShellTokenType.RedirectError || token.Type == ShellTokenType.RedirectErrorAppend)
                {
                    if (_position >= _tokens.Count || Current.Type != ShellTokenType.Word)
                        throw Error($"Missing target for operator '{token.Value}'.");

                    string target = Current.Value;
                    _position++;

                    command.Redirections.Add(new ShellRedirection(token.Type, target));
                    continue;
                }

                throw Error($"Unexpected token '{token.Value}'.");
            }

            if (command.Arguments.Count == 0)
                throw Error("Missing command name.");

            return command;
        }

        private ShellToken Current => _tokens[_position];

        private FormatException Error(string message)
        {
            int position = _position < _tokens.Count ? Current.Position : -1;
            return new FormatException(position >= 0 ? $"{message} Position: {position}." : message);
        }
    }
}
