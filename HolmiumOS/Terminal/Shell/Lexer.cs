using System.Text;

namespace HolmiumOS.Terminal.Shell
{
    public sealed class Lexer
    {
        private readonly string _input;
        private readonly List<ShellToken> _tokens = new List<ShellToken>();
        private readonly StringBuilder _word = new StringBuilder();
        private int _position;
        private int _wordPosition;
        private bool _wordStarted;
        private readonly int _lastExitCode;

        public Lexer(string input, int lastExitCode = 0)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _lastExitCode = lastExitCode;
        }

        public List<ShellToken> Tokenize()
        {
            while (_position < _input.Length)
            {
                char current = _input[_position];

                if (char.IsWhiteSpace(current))
                {
                    FlushWord();
                    _position++;
                    continue;
                }

                if (current == '\'')
                {
                    ReadSingleQuoted();
                    continue;
                }

                if (current == '"')
                {
                    ReadDoubleQuoted();
                    continue;
                }

                if (current == '\\')
                {
                    ReadEscapedCharacter();
                    continue;
                }

                if (TryReadOperator())
                    continue;

                if (current == '$' && _position + 1 < _input.Length && _input[_position + 1] == '?')
                {
                    _word.Append(_lastExitCode.ToString());
                    _wordStarted = true;
                    _position += 2;
                    continue;
                }

                AppendCharacter(current);
                _position++;
            }

            FlushWord();
            return _tokens;
        }


        private bool TryReadOperator()
        {
            if (_position + 3 < _input.Length && _input.Substring(_position, 4) == "2>&1" && (!_wordStarted || _word.ToString() == "2"))
            {
                if (_wordStarted && _word.ToString() == "2")
                {
                    _word.Clear();
                    _wordStarted = false;
                }

                AddOperator(ShellTokenType.RedirectErrorToOutput, "2>&1", 4);
                return true;
            }

            if (_position + 2 < _input.Length && _input.Substring(_position, 3) == "2>>" && (!_wordStarted || _word.ToString() == "2"))
            {
                if (_wordStarted && _word.ToString() == "2")
                {
                    _word.Clear();
                    _wordStarted = false;
                }

                AddOperator(ShellTokenType.RedirectErrorAppend, "2>>", 3);
                return true;
            }

            if (_position + 1 < _input.Length && _input.Substring(_position, 2) == "2>" && (!_wordStarted || _word.ToString() == "2"))
            {
                if (_wordStarted && _word.ToString() == "2")
                {
                    _word.Clear();
                    _wordStarted = false;
                }

                AddOperator(ShellTokenType.RedirectError, "2>", 2);
                return true;
            }

            if (_input[_position] == '|')
            {
                AddOperator(ShellTokenType.Pipe, "|", 1);
                return true;
            }

            if (_input[_position] == '>')
            {
                if (_position + 1 < _input.Length && _input[_position + 1] == '>')
                    AddOperator(ShellTokenType.RedirectAppend, ">>", 2);
                else
                    AddOperator(ShellTokenType.RedirectOutput, ">", 1);

                return true;
            }

            if (_input[_position] == '<')
            {
                if (_position + 1 < _input.Length && _input[_position + 1] == '<')
                    AddOperator(ShellTokenType.HereDocument, "<<", 2);
                else
                    AddOperator(ShellTokenType.RedirectInput, "<", 1);

                return true;
            }

            return false;
        }

        private void AddOperator(ShellTokenType type, string value, int length)
        {
            FlushWord();
            _tokens.Add(new ShellToken(type, value, _position));
            _position += length;
        }

        private void ReadSingleQuoted()
        {
            int start = _position;
            _wordStarted = true;

            if (_word.Length == 0)
                _wordPosition = start;

            _position++;

            while (_position < _input.Length && _input[_position] != '\'')
                _word.Append(_input[_position++]);

            if (_position >= _input.Length)
                throw new FormatException($"Unterminated single quote at position {start}.");

            _position++;
        }

        private void ReadDoubleQuoted()
        {
            int start = _position;
            _wordStarted = true;

            if (_word.Length == 0)
                _wordPosition = start;

            _position++;

            while (_position < _input.Length)
            {
                char current = _input[_position++];

                if (current == '$' && _position < _input.Length && _input[_position] == '?')
                {
                    _word.Append(_lastExitCode.ToString());
                    _position++;
                    continue;
                }

                if (current == '\\' && _position < _input.Length)
                {
                    char escaped = _input[_position];

                    if (escaped == '"' || escaped == '\\' || escaped == '$')
                    {
                        _word.Append(escaped);
                        _position++;
                        continue;
                    }

                    _word.Append('\\');
                    continue;
                }

                _word.Append(current);
            }

            throw new FormatException($"Unterminated double quote at position {start}.");
        }

        private void ReadEscapedCharacter()
        {
            int start = _position;
            _position++;

            if (_position >= _input.Length)
                throw new FormatException($"Incomplete escape sequence at position {start}.");

            if (!_wordStarted && _word.Length == 0)
                _wordPosition = start;

            _wordStarted = true;
            _word.Append(_input[_position++]);
        }

        private void AppendCharacter(char character)
        {
            if (!_wordStarted && _word.Length == 0)
                _wordPosition = _position;

            _wordStarted = true;
            _word.Append(character);
        }

        private void FlushWord()
        {
            if (!_wordStarted)
                return;

            _tokens.Add(new ShellToken(ShellTokenType.Word, _word.ToString(), _wordPosition));
            _word.Clear();
            _wordStarted = false;
        }
    }
}
