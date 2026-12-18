using System;
using System.Collections.Generic;
using HolmiumOS.Terminal.Commands.VFS;

namespace HolmiumOS.Terminal.Commands
{
    public sealed class CommandRegistry
    {
        private readonly Dictionary<string, ICommand> _commands = new Dictionary<string, ICommand>(StringComparer.OrdinalIgnoreCase);

        public void Register(ICommand command)
        {
            if (command == null)
                throw new ArgumentNullException(nameof(command));

            if (string.IsNullOrWhiteSpace(command.Name))
                throw new ArgumentException("Command name cannot be empty.", nameof(command));

            _commands[command.Name] = command;
        }

        public bool TryGet(string name, out ICommand? command)
        {
            return _commands.TryGetValue(name, out command);
        }

        public IEnumerable<ICommand> GetAll()
        {
            return _commands.Values;
        }

        public static CommandRegistry CreateDefault()
        {
            CommandRegistry registry = new CommandRegistry();

            registry.Register(new Head());
            
            return registry;
        }
    }
}