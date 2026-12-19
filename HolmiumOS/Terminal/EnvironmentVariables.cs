using System.Collections.Generic;

namespace HolmiumOS.Terminal
{
    public sealed class EnvironmentVariables
    {
        private readonly Dictionary<string, string> _variables = new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, string> All
        {
            get
            {
                lock (_variables)
                    return new Dictionary<string, string>(_variables);
            }
        }

        public bool TryGet(string name, out string value)
        {
            lock (_variables)
                return _variables.TryGetValue(name, out value!);
        }

        public void Set(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Variable name cannot be empty.", nameof(name));

            lock (_variables)
                _variables[name] = value;
        }

        public bool Remove(string name)
        {
            lock (_variables)
                return _variables.Remove(name);
        }

        public void Clear()
        {
            lock (_variables)
                _variables.Clear();
        }
    }
}