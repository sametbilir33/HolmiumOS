using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using HolmiumOS.System;

namespace HolmiumOS.Terminal.Commands.Shell
{
    public sealed class BashScriptCommand : ICommand
    {
        public string Name { get; }
        public string Description => "Bash uyumlu kabuk betiklerini çalıştırır.";

        private sealed record PreparedScriptLine(string Text, string? HereDocumentContent = null);

        private readonly Dictionary<string, List<PreparedScriptLine>> _functions = new(StringComparer.Ordinal);
        private readonly Stack<string[]> _arguments = new();
        private readonly Dictionary<string, string> _localVariables = new(StringComparer.Ordinal);
        private int _lastExitCode;
        private bool _exitRequested;
        private int _exitCode;
        private bool _returnRequested;
        private int _returnCode;
        private bool _breakRequested;
        private bool _continueRequested;

        public BashScriptCommand(string name = "bash")
        {
            Name = name;
        }

        public int Execute(CommandContext context, string[] args)
        {
            if (args.Length == 0)
            {
                context.WriteError($"{Name}: script dosyası belirtilmedi.\n");
                return 2;
            }

            string path = context.ResolvePath(args[0]);
            Stream? stream = FileSystemManager.OpenStream(path, FileMode.Open, FileAccess.Read, context.WorkingDirectory);

            if (stream == null)
            {
                context.WriteError($"{Name}: dosya açılamadı: {args[0]}\n");
                return 1;
            }

            string source;
            using (stream)
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                source = reader.ReadToEnd();

            _functions.Clear();
            _arguments.Clear();
            _localVariables.Clear();
            _lastExitCode = 0;
            _exitRequested = false;
            _exitCode = 0;
            _returnRequested = false;
            _returnCode = 0;
            _breakRequested = false;
            _continueRequested = false;

            _arguments.Push(args.Skip(1).ToArray());

            try
            {
                List<PreparedScriptLine> lines = PrepareLines(source);
                ExecuteBlock(context, lines, 0, lines.Count);
                return _exitRequested ? _exitCode : _lastExitCode;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                context.WriteError($"{Name}: {ex.Message}\n");
                return 1;
            }
            finally
            {
                _arguments.Clear();
                _localVariables.Clear();
            }
        }

        private static List<PreparedScriptLine> PrepareLines(string source)
        {
            string[] rawLines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            List<PreparedScriptLine> result = new();
            StringBuilder continuation = new();
            bool inSingleQuote = false;
            bool inDoubleQuote = false;

            for (int i = 0; i < rawLines.Length; i++)
            {
                string raw = rawLines[i];
                string trimmed = raw.Trim();

                if (i == 0 && continuation.Length == 0 && trimmed.StartsWith("#!", StringComparison.Ordinal))
                    continue;

                if (continuation.Length == 0 && (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal)))
                {
                    result.Add(new PreparedScriptLine(string.Empty));
                    continue;
                }

                UpdateQuoteState(raw, ref inSingleQuote, ref inDoubleQuote);

                if (!inSingleQuote && raw.EndsWith("\\", StringComparison.Ordinal) && !IsEscapedBackslash(raw))
                {
                    continuation.Append(raw[..^1]).Append(' ');
                    continue;
                }

                string fullLine = continuation.Length > 0 ? continuation.Append(raw).ToString() : raw;
                continuation.Clear();
                inSingleQuote = false;
                inDoubleQuote = false;

                if (TryExtractHereDocument(fullLine, rawLines, ref i, out string commandLine, out string? hereDoc))
                {
                    result.Add(new PreparedScriptLine(commandLine, hereDoc));
                    continue;
                }

                result.Add(new PreparedScriptLine(fullLine));
            }

            if (continuation.Length > 0)
                result.Add(new PreparedScriptLine(continuation.ToString()));

            return result;
        }

        private static bool TryExtractHereDocument(
            string line,
            string[] rawLines,
            ref int currentIndex,
            out string commandLine,
            out string? hereDocContent)
        {
            hereDocContent = null;
            Match match = Regex.Match(line, @"<<(-?)\s*(['""]?)([A-Za-z0-9_]+)\2\s*$");
            if (!match.Success)
            {
                commandLine = line;
                return false;
            }

            bool stripTabs = match.Groups[1].Value == "-";
            bool quotedDelimiter = !string.IsNullOrEmpty(match.Groups[2].Value);
            string delimiter = match.Groups[3].Value;

            commandLine = line[..match.Index].TrimEnd();
            StringBuilder content = new();

            int j = currentIndex + 1;
            while (j < rawLines.Length)
            {
                string docLine = rawLines[j].TrimEnd('\r');
                string checkLine = stripTabs ? docLine.TrimStart('\t') : docLine;

                if (checkLine == delimiter)
                {
                    currentIndex = j;
                    hereDocContent = content.ToString();
                    return true;
                }

                content.Append(checkLine).Append('\n');
                j++;
            }

            currentIndex = rawLines.Length - 1;
            hereDocContent = content.ToString();
            return true;
        }

        private static bool IsEscapedBackslash(string s)
        {
            int count = 0;
            for (int i = s.Length - 1; i >= 0 && s[i] == '\\'; i--)
                count++;
            return count % 2 == 0;
        }

        private static void UpdateQuoteState(string line, ref bool singleQuote, ref bool doubleQuote)
        {
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\\' && !singleQuote && i + 1 < line.Length)
                {
                    i++;
                    continue;
                }

                if (c == '\'' && !doubleQuote)
                    singleQuote = !singleQuote;
                else if (c == '"' && !singleQuote)
                    doubleQuote = !doubleQuote;
            }
        }

        private int ExecuteBlock(CommandContext context, List<PreparedScriptLine> lines, int start, int end)
        {
            int i = start;

            while (i < end && !_exitRequested && !_returnRequested && !_breakRequested && !_continueRequested)
            {
                context.ThrowIfCancellationRequested();
                PreparedScriptLine item = lines[i];
                string line = item.Text.Trim();

                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    i++;
                    continue;
                }

                if (TryFunctionDefinition(lines, ref i, end))
                    continue;

                if (StartsWithKeyword(line, "if"))
                {
                    i = ExecuteIf(context, lines, i, end);
                    continue;
                }

                if (StartsWithKeyword(line, "while"))
                {
                    i = ExecuteWhile(context, lines, i, end);
                    continue;
                }

                if (StartsWithKeyword(line, "for"))
                {
                    i = ExecuteFor(context, lines, i, end);
                    continue;
                }

                if (StartsWithKeyword(line, "case"))
                {
                    i = ExecuteCase(context, lines, i, end);
                    continue;
                }

                if (line is "fi" or "done" or "esac" or "else" or "then" or "do" || StartsWithKeyword(line, "elif"))
                {
                    i++;
                    continue;
                }

                _lastExitCode = ExecuteLine(context, item);
                i++;
            }

            return _lastExitCode;
        }

        private bool TryFunctionDefinition(List<PreparedScriptLine> lines, ref int index, int end)
        {
            string line = lines[index].Text.Trim();
            Match match = Regex.Match(line, @"^(?:function\s+)?([a-zA-Z_][a-zA-Z0-9_]*)\s*(?:\(\s*\))?\s*(\{)?$");

            if (!match.Success)
                return false;

            string name = match.Groups[1].Value;
            bool hasOpeningBrace = match.Groups[2].Success;
            int open = index + 1;

            if (!hasOpeningBrace)
            {
                if (open >= end || lines[open].Text.Trim() != "{")
                    return false;
                open++;
            }

            int close = FindClosingBrace(lines, open, end);
            if (close < 0)
                throw new FormatException($"'{name}' fonksiyonu için kapanış '}}' bulunamadı.");

            _functions[name] = lines.GetRange(open, close - open);
            index = close + 1;
            return true;
        }

        private static int FindClosingBrace(List<PreparedScriptLine> lines, int start, int end)
        {
            int depth = 1;
            bool inSingle = false;
            bool inDouble = false;

            for (int i = start; i < end; i++)
            {
                string line = lines[i].Text.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;

                for (int j = 0; j < line.Length; j++)
                {
                    char c = line[j];
                    if (c == '\\' && !inSingle && j + 1 < line.Length)
                    {
                        j++;
                        continue;
                    }
                    if (c == '\'' && !inDouble)
                        inSingle = !inSingle;
                    else if (c == '"' && !inSingle)
                        inDouble = !inDouble;
                    else if (!inSingle && !inDouble)
                    {
                        if (c == '{')
                            depth++;
                        else if (c == '}')
                        {
                            depth--;
                            if (depth == 0)
                                return i;
                        }
                    }
                }
            }

            return -1;
        }

        private int ExecuteIf(CommandContext context, List<PreparedScriptLine> lines, int index, int end)
        {
            int finish = FindMatchingBlock(lines, index, end, "if", "fi");
            if (finish < 0)
                throw new FormatException("if bloğu için fi bulunamadı.");

            List<(string condition, int start, int end)> branches = new();
            string currentCondition = StripTrailingClause(lines[index].Text.Trim()[2..], "then");
            int bodyStart = index + 1;
            if (bodyStart < finish && lines[bodyStart].Text.Trim() == "then")
                bodyStart++;

            int depth = 0;
            for (int i = bodyStart; i < finish; i++)
            {
                string line = lines[i].Text.Trim();

                if (StartsWithKeyword(line, "if"))
                    depth++;
                else if (line == "fi")
                    depth--;

                if (depth != 0)
                    continue;

                if (StartsWithKeyword(line, "elif"))
                {
                    branches.Add((currentCondition, bodyStart, i));
                    currentCondition = StripTrailingClause(line[4..], "then");
                    bodyStart = i + 1;
                    if (bodyStart < finish && lines[bodyStart].Text.Trim() == "then")
                        bodyStart++;
                }
                else if (line == "else")
                {
                    branches.Add((currentCondition, bodyStart, i));
                    currentCondition = "__ELSE__";
                    bodyStart = i + 1;
                }
            }

            branches.Add((currentCondition, bodyStart, finish));

            foreach (var branch in branches)
            {
                bool matched = branch.condition == "__ELSE__" || EvaluateCondition(context, branch.condition);
                if (matched)
                {
                    ExecuteBlock(context, lines, branch.start, branch.end);
                    break;
                }
            }

            return finish + 1;
        }

        private int ExecuteWhile(CommandContext context, List<PreparedScriptLine> lines, int index, int end)
        {
            int finish = FindMatchingBlock(lines, index, end, "while", "done");
            if (finish < 0)
                throw new FormatException("while bloğu için done bulunamadı.");

            string condition = StripTrailingClause(lines[index].Text.Trim()[5..], "do");
            int bodyStart = index + 1;
            if (bodyStart < finish && lines[bodyStart].Text.Trim() == "do")
                bodyStart++;

            int iterations = 0;
            while (!_exitRequested && !_returnRequested && EvaluateCondition(context, condition))
            {
                context.ThrowIfCancellationRequested();

                _breakRequested = false;
                _continueRequested = false;

                ExecuteBlock(context, lines, bodyStart, finish);

                if (_breakRequested)
                {
                    _breakRequested = false;
                    break;
                }

                _continueRequested = false;

                if (++iterations > 100000)
                    throw new InvalidOperationException("while döngüsü güvenlik sınırını aştı.");
            }

            return finish + 1;
        }

        private int ExecuteFor(CommandContext context, List<PreparedScriptLine> lines, int index, int end)
        {
            int finish = FindMatchingBlock(lines, index, end, "for", "done");
            if (finish < 0)
                throw new FormatException("for bloğu için done bulunamadı.");

            string header = StripTrailingClause(lines[index].Text.Trim(), "do");
            Match match = Regex.Match(header, @"^for\s+([a-zA-Z_][a-zA-Z0-9_]*)\s+in\s+(.+)$");
            if (!match.Success)
                throw new FormatException("Geçersiz for sözdizimi.");

            string variable = match.Groups[1].Value;
            string expandedValues = Expand(context, match.Groups[2].Value);
            string[] items = SplitArguments(expandedValues);

            int bodyStart = index + 1;
            if (bodyStart < finish && lines[bodyStart].Text.Trim() == "do")
                bodyStart++;

            foreach (string item in items)
            {
                context.ThrowIfCancellationRequested();
                if (_exitRequested || _returnRequested)
                    break;

                SetVariable(context, variable, item);

                _breakRequested = false;
                _continueRequested = false;

                ExecuteBlock(context, lines, bodyStart, finish);

                if (_breakRequested)
                {
                    _breakRequested = false;
                    break;
                }

                _continueRequested = false;
            }

            return finish + 1;
        }

        private int ExecuteCase(CommandContext context, List<PreparedScriptLine> lines, int index, int end)
        {
            int finish = FindMatchingBlock(lines, index, end, "case", "esac");
            if (finish < 0)
                throw new FormatException("case bloğu için esac bulunamadı.");

            Match match = Regex.Match(lines[index].Text.Trim(), @"^case\s+(.+?)\s+in$");
            if (!match.Success)
                throw new FormatException("Geçersiz case sözdizimi.");

            string value = Expand(context, match.Groups[1].Value);
            int i = index + 1;

            while (i < finish)
            {
                string patternLine = lines[i].Text.Trim();
                if (patternLine.Length == 0 || patternLine.StartsWith("#", StringComparison.Ordinal))
                {
                    i++;
                    continue;
                }

                int separator = FindCaseSeparator(patternLine);
                if (separator < 0)
                {
                    i++;
                    continue;
                }

                string rawPatterns = patternLine[..separator].TrimStart('(');
                string[] patterns = rawPatterns
                    .Split('|')
                    .Select(p => UnquoteToken(Expand(context, p.Trim())))
                    .ToArray();

                string restOfLine = patternLine[(separator + 1)..].Trim();
                List<PreparedScriptLine> caseBody = new();

                if (restOfLine.EndsWith(";;", StringComparison.Ordinal))
                {
                    caseBody.Add(new PreparedScriptLine(restOfLine[..^2].Trim(), lines[i].HereDocumentContent));
                    i++;
                }
                else
                {
                    if (restOfLine.Length > 0)
                        caseBody.Add(new PreparedScriptLine(restOfLine, lines[i].HereDocumentContent));

                    i++;
                    while (i < finish)
                    {
                        string current = lines[i].Text.Trim();
                        if (current.EndsWith(";;", StringComparison.Ordinal))
                        {
                            string before = current[..^2].Trim();
                            if (before.Length > 0)
                                caseBody.Add(new PreparedScriptLine(before, lines[i].HereDocumentContent));
                            i++;
                            break;
                        }
                        caseBody.Add(lines[i]);
                        i++;
                    }
                }

                if (patterns.Any(pattern => WildcardMatch(value, pattern)))
                {
                    ExecuteBlock(context, caseBody, 0, caseBody.Count);
                    break;
                }
            }

            return finish + 1;
        }

        private static int FindCaseSeparator(string line)
        {
            bool inSingle = false;
            bool inDouble = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\\' && !inSingle && i + 1 < line.Length)
                {
                    i++;
                    continue;
                }
                if (c == '\'' && !inDouble)
                    inSingle = !inSingle;
                else if (c == '"' && !inSingle)
                    inDouble = !inDouble;
                else if (!inSingle && !inDouble && c == ')')
                    return i;
            }
            return -1;
        }

        private static string StripTrailingClause(string text, string keyword)
        {
            string trimmed = text.Trim();
            Match m = Regex.Match(trimmed, $@"^(.*?)(?:;\s*|\s+)\b{Regex.Escape(keyword)}\b\s*$");
            return m.Success ? m.Groups[1].Value.Trim() : trimmed;
        }

        private int ExecuteLine(CommandContext context, PreparedScriptLine item)
        {
            string line = item.Text.Trim();
            if (line.Length == 0)
                return 0;

            List<string> tokens = SplitLogical(line);
            string? pendingOp = null;

            for (int idx = 0; idx < tokens.Count; idx++)
            {
                string token = tokens[idx];
                if (_exitRequested || _returnRequested || _breakRequested || _continueRequested)
                    break;

                if (token is "&&" or "||")
                {
                    pendingOp = token;
                    continue;
                }

                if (pendingOp == "&&" && _lastExitCode != 0)
                {
                    pendingOp = null;
                    continue;
                }

                if (pendingOp == "||" && _lastExitCode == 0)
                {
                    pendingOp = null;
                    continue;
                }

                pendingOp = null;
                string? hereDoc = idx == tokens.Count - 1 ? item.HereDocumentContent : null;
                _lastExitCode = ExecuteSingle(context, token.Trim(), hereDoc);
            }

            return _lastExitCode;
        }

        private int ExecuteSingle(CommandContext context, string line, string? hereDocumentContent)
        {
            if (line.Length == 0)
                return 0;

            if (hereDocumentContent != null)
            {
                string inputText = Expand(context, hereDocumentContent);
                using MemoryStream hereStream = new(Encoding.UTF8.GetBytes(inputText));
                CommandContext hereContext = context.WithStreams(standardInput: hereStream, isolateWorkingDirectory: false);
                return ExecuteSingleWithoutHereDoc(hereContext, line);
            }

            if (TryExtractHereString(context, line, out string cmdWithoutHereString, out MemoryStream? hereStringStream))
            {
                using (hereStringStream)
                {
                    CommandContext subContext = context.WithStreams(standardInput: hereStringStream, isolateWorkingDirectory: false);
                    return ExecuteSingleWithoutHereDoc(subContext, cmdWithoutHereString);
                }
            }

            return ExecuteSingleWithoutHereDoc(context, line);
        }

        private static bool TryExtractHereString(CommandContext context, string line, out string commandPart, out MemoryStream? inputStream)
        {
            inputStream = null;
            int idx = IndexOfUnquotedHereString(line);
            if (idx < 0)
            {
                commandPart = line;
                return false;
            }

            commandPart = line[..idx].TrimEnd();
            string rawValue = line[(idx + 3)..].Trim();
            string expanded = new BashScriptCommandHelper().ExpandHereString(context, rawValue);
            inputStream = new MemoryStream(Encoding.UTF8.GetBytes(expanded + "\n"));
            return true;
        }

        private sealed class BashScriptCommandHelper
        {
            public string ExpandHereString(CommandContext context, string value)
            {
                string unquoted = UnquoteToken(value);
                return Regex.Replace(unquoted, @"\$([A-Za-z_][A-Za-z0-9_]*)", m =>
                    context.EnvironmentVariables.TryGet(m.Groups[1].Value, out string v) ? v : string.Empty);
            }
        }

        private static int IndexOfUnquotedHereString(string line)
        {
            bool inSingle = false;
            bool inDouble = false;
            for (int i = 0; i + 2 < line.Length; i++)
            {
                char c = line[i];
                if (c == '\\' && !inSingle && i + 1 < line.Length)
                {
                    i++;
                    continue;
                }
                if (c == '\'' && !inDouble)
                    inSingle = !inSingle;
                else if (c == '"' && !inSingle)
                    inDouble = !inDouble;
                else if (!inSingle && !inDouble && c == '<' && line[i + 1] == '<' && line[i + 2] == '<')
                    return i;
            }
            return -1;
        }

        private int ExecuteSingleWithoutHereDoc(CommandContext context, string line)
        {
            if (line == "break")
            {
                _breakRequested = true;
                return 0;
            }

            if (line == "continue")
            {
                _continueRequested = true;
                return 0;
            }

            if (line == "return" || line.StartsWith("return ", StringComparison.Ordinal))
            {
                string[] parts = SplitArguments(Expand(context, line));
                _returnCode = parts.Length > 1 && int.TryParse(parts[1], out int code) ? code : _lastExitCode;
                _returnRequested = true;
                return _returnCode;
            }

            if (line == "exit" || line.StartsWith("exit ", StringComparison.Ordinal))
            {
                string[] parts = SplitArguments(Expand(context, line));
                _exitCode = parts.Length > 1 && int.TryParse(parts[1], out int code) ? code : _lastExitCode;
                _exitRequested = true;
                return _exitCode;
            }

            if (line.StartsWith("local ", StringComparison.Ordinal))
            {
                foreach (string assignment in SplitArguments(line[6..]))
                {
                    int sep = assignment.IndexOf('=');
                    if (sep > 0)
                    {
                        string name = assignment[..sep];
                        string val = UnquoteToken(Expand(context, assignment[(sep + 1)..]));
                        _localVariables[name] = val;
                        context.EnvironmentVariables.Set(name, val);
                    }
                    else
                    {
                        _localVariables[assignment] = string.Empty;
                    }
                }
                return 0;
            }

            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                foreach (string assignment in SplitArguments(line[7..]))
                {
                    int sep = assignment.IndexOf('=');
                    if (sep > 0)
                    {
                        string name = assignment[..sep];
                        string val = UnquoteToken(Expand(context, assignment[(sep + 1)..]));
                        SetVariable(context, name, val);
                    }
                }
                return 0;
            }

            if (line.StartsWith("unset ", StringComparison.Ordinal))
            {
                foreach (string name in SplitArguments(line[6..]))
                {
                    _localVariables.Remove(name);
                    context.EnvironmentVariables.Remove(name);
                }
                return 0;
            }

            if (line == "read" || line.StartsWith("read ", StringComparison.Ordinal))
                return ReadVariables(context, line.Length > 4 ? line[5..] : string.Empty);

            Match assignmentMatch = Regex.Match(line, @"^([a-zA-Z_][a-zA-Z0-9_]*)=(.*)$");
            if (assignmentMatch.Success && !ContainsUnquotedOperator(line))
            {
                string name = assignmentMatch.Groups[1].Value;
                string rawVal = assignmentMatch.Groups[2].Value;
                string expanded = Expand(context, rawVal);
                SetVariable(context, name, expanded);
                return 0;
            }

            if (line.StartsWith("printf ", StringComparison.Ordinal) && !ContainsUnquotedOperator(line))
                return Printf(context, line[7..]);

            string expandedLine = Expand(context, line);
            string[] args = SplitArguments(expandedLine);

            if (args.Length > 0 && !ContainsUnquotedOperator(expandedLine) && _functions.TryGetValue(args[0], out List<PreparedScriptLine>? body))
            {
                _arguments.Push(args.Skip(1).ToArray());
                Dictionary<string, string> savedLocals = new(_localVariables, StringComparer.Ordinal);
                try
                {
                    ExecuteBlock(context, body, 0, body.Count);
                    int code = _returnRequested ? _returnCode : _lastExitCode;
                    _returnRequested = false;
                    _returnCode = 0;
                    return code;
                }
                finally
                {
                    _arguments.Pop();
                    _localVariables.Clear();
                    foreach (var kv in savedLocals)
                        _localVariables[kv.Key] = kv.Value;
                }
            }

            // >, >>, <, 2>, 2>>, 2>&1 ve | işlemlerini mevcut Executor hattına devret.
            return context.ExecuteShellLine(expandedLine);
        }

        private static bool ContainsUnquotedOperator(string line)
        {
            bool inSingle = false;
            bool inDouble = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\\' && !inSingle && i + 1 < line.Length)
                {
                    i++;
                    continue;
                }
                if (c == '\'' && !inDouble)
                    inSingle = !inSingle;
                else if (c == '"' && !inSingle)
                    inDouble = !inDouble;
                else if (!inSingle && !inDouble && c is '>' or '<' or '|')
                    return true;
            }
            return false;
        }

        private void SetVariable(CommandContext context, string name, string value)
        {
            if (_localVariables.ContainsKey(name))
                _localVariables[name] = value;
            context.EnvironmentVariables.Set(name, value);
        }

        private int ReadVariables(CommandContext context, string expression)
        {
            string[] names = SplitArguments(expression);
            if (names.Length == 0)
                names = new[] { "REPLY" };

            string input;
            if (context.StandardInput != Stream.Null && context.StandardInput.CanRead && context.StandardInput.Length > 0)
            {
                using StreamReader sr = new(context.StandardInput, Encoding.UTF8, leaveOpen: true);
                input = sr.ReadLine() ?? string.Empty;
            }
            else
            {
                input = context.ReadLine() ?? string.Empty;
            }

            string[] values = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < names.Length; i++)
            {
                string value = i < values.Length ? values[i] : string.Empty;
                if (i == names.Length - 1 && names.Length > 1 && i < values.Length)
                    value = string.Join(" ", values.Skip(i));

                SetVariable(context, names[i], value);
            }

            return 0;
        }

        private int Printf(CommandContext context, string expression)
        {
            string[] args = SplitArguments(Expand(context, expression));
            if (args.Length == 0)
                return 0;

            string format = args[0];
            int index = 1;
            StringBuilder output = new();

            for (int i = 0; i < format.Length; i++)
            {
                if (format[i] == '\\' && i + 1 < format.Length)
                {
                    char escaped = format[++i];
                    output.Append(escaped switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        'r' => '\r',
                        '\\' => '\\',
                        'a' => '\a',
                        'b' => '\b',
                        'f' => '\f',
                        'v' => '\v',
                        _ => escaped
                    });
                    continue;
                }

                if (format[i] == '%' && i + 1 < format.Length)
                {
                    if (format[i + 1] == '%')
                    {
                        output.Append('%');
                        i++;
                        continue;
                    }

                    Match spec = Regex.Match(format[i..], @"^%([-+ #0]*\d*(?:\.\d+)?)([diouxXfFeEgGcs])");
                    if (spec.Success)
                    {
                        string flags = spec.Groups[1].Value;
                        char type = spec.Groups[2].Value[0];
                        string value = index < args.Length ? args[index++] : "0";
                        output.Append(FormatValue(value, flags, type));
                        i += spec.Length - 1;
                        continue;
                    }
                }

                output.Append(format[i]);
            }

            context.Write(output.ToString());
            return 0;
        }

        private static string FormatValue(string value, string format, char type)
        {
            Match widthMatch = Regex.Match(format, @"\d+");
            int width = widthMatch.Success ? int.Parse(widthMatch.Value, CultureInfo.InvariantCulture) : 0;
            bool leftAlign = format.Contains('-');

            if (type == 's')
                return leftAlign ? value.PadRight(width) : value.PadLeft(width);

            if (type == 'c')
            {
                string ch = value.Length > 0 ? value[..1] : string.Empty;
                return leftAlign ? ch.PadRight(width) : ch.PadLeft(width);
            }

            if ("diouxX".Contains(type))
            {
                long number = long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) ? parsed : 0;
                string result = type switch
                {
                    'o' => Convert.ToString(number, 8),
                    'x' => Convert.ToString(number, 16),
                    'X' => Convert.ToString(number, 16).ToUpperInvariant(),
                    _ => number.ToString(CultureInfo.InvariantCulture)
                };

                if (leftAlign)
                    return result.PadRight(width);

                return result.PadLeft(width, format.Contains('0') ? '0' : ' ');
            }

            if ("fFeEgG".Contains(type))
            {
                double number = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : 0;
                int precision = 6;
                Match precisionMatch = Regex.Match(format, @"\.(\d+)");
                if (precisionMatch.Success)
                    precision = int.Parse(precisionMatch.Value, CultureInfo.InvariantCulture);

                string result = number.ToString("F" + precision, CultureInfo.InvariantCulture);
                if (leftAlign)
                    return result.PadRight(width);

                return result.PadLeft(width, format.Contains('0') ? '0' : ' ');
            }

            return value;
        }

        private bool EvaluateCondition(CommandContext context, string condition)
        {
            condition = condition.Trim();
            if (condition.StartsWith("!", StringComparison.Ordinal))
                return !EvaluateCondition(context, condition[1..]);

            condition = Regex.Replace(condition, @"^\[\[?\s*|\s*\]\]?$", "").Trim();

            Match binary = Regex.Match(condition, @"^(.+?)\s+(-eq|-ne|-gt|-ge|-lt|-le|==|!=|>|<)\s+(.+)$");
            if (binary.Success)
            {
                string left = UnquoteToken(Expand(context, binary.Groups[1].Value));
                string op = binary.Groups[2].Value;
                string right = UnquoteToken(Expand(context, binary.Groups[3].Value));

                if (op is "-eq" or "-ne" or "-gt" or "-ge" or "-lt" or "-le")
                {
                    long a = ParseNumber(left);
                    long b = ParseNumber(right);

                    return op switch
                    {
                        "-eq" => a == b,
                        "-ne" => a != b,
                        "-gt" => a > b,
                        "-ge" => a >= b,
                        "-lt" => a < b,
                        "-le" => a <= b,
                        _ => false
                    };
                }

                int comparison = string.Compare(left, right, StringComparison.Ordinal);
                return op switch
                {
                    "==" => comparison == 0,
                    "!=" => comparison != 0,
                    ">" => comparison > 0,
                    "<" => comparison < 0,
                    _ => false
                };
            }

            Match unary = Regex.Match(condition, @"^(-[fdzesn])\s+(.+)$");
            if (unary.Success)
            {
                string flag = unary.Groups[1].Value;
                string target = UnquoteToken(Expand(context, unary.Groups[2].Value));
                string resolved = context.ResolvePath(target);

                return flag switch
                {
                    "-z" => string.IsNullOrEmpty(target),
                    "-n" => !string.IsNullOrEmpty(target),
                    "-f" => FileSystemManager.FileExists(resolved),
                    "-d" => FileSystemManager.DirectoryExists(resolved),
                    "-e" => FileSystemManager.FileExists(resolved) || FileSystemManager.DirectoryExists(resolved),
                    "-s" => FileSystemManager.FileExists(resolved),
                    _ => false
                };
            }

            string value = UnquoteToken(Expand(context, condition));
            return value.Length > 0 && !value.Equals("false", StringComparison.OrdinalIgnoreCase) && value != "0";
        }

        private string Expand(CommandContext context, string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            StringBuilder result = new(value.Length);
            bool inSingle = false;
            bool inDouble = false;

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];

                if (c == '\'' && !inDouble)
                {
                    inSingle = !inSingle;
                    result.Append(c);
                    continue;
                }

                if (c == '"' && !inSingle)
                {
                    inDouble = !inDouble;
                    result.Append(c);
                    continue;
                }

                if (c == '\\' && !inSingle && i + 1 < value.Length)
                {
                    char next = value[i + 1];
                    if (!inDouble || next is '$' or '`' or '"' or '\\')
                    {
                        result.Append(next);
                        i++;
                        continue;
                    }
                }

                if (inSingle)
                {
                    result.Append(c);
                    continue;
                }

                if (c == '$' && i + 1 < value.Length)
                {
                    if (value[i + 1] == '(' && i + 2 < value.Length && value[i + 2] == '(')
                    {
                        int closeIdx = FindMatchingDoubleParen(value, i + 3);
                        if (closeIdx > i + 3)
                        {
                            string expr = value[(i + 3)..closeIdx];
                            string expandedExpr = Expand(context, expr);
                            long val = EvaluateArithmetic(expandedExpr);
                            result.Append(val.ToString(CultureInfo.InvariantCulture));
                            i = closeIdx + 1;
                            continue;
                        }
                    }

                    if (value[i + 1] == '(')
                    {
                        int closeIdx = FindMatchingParen(value, i + 2);
                        if (closeIdx >= i + 2)
                        {
                            string cmd = value[(i + 2)..closeIdx];
                            string captured = CaptureCommandOutput(context, cmd);
                            result.Append(captured);
                            i = closeIdx;
                            continue;
                        }
                    }

                    if (value[i + 1] == '{')
                    {
                        int closeBrace = value.IndexOf('}', i + 2);
                        if (closeBrace > i + 2)
                        {
                            string name = value[(i + 2)..closeBrace];
                            result.Append(GetVariable(context, name));
                            i = closeBrace;
                            continue;
                        }
                    }

                    char next = value[i + 1];
                    if (next == '?')
                    {
                        result.Append(_lastExitCode.ToString(CultureInfo.InvariantCulture));
                        i++;
                        continue;
                    }
                    if (next == '#')
                    {
                        int count = _arguments.Count > 0 ? _arguments.Peek().Length : 0;
                        result.Append(count.ToString(CultureInfo.InvariantCulture));
                        i++;
                        continue;
                    }
                    if (next is '@' or '*')
                    {
                        string[] args = _arguments.Count > 0 ? _arguments.Peek() : Array.Empty<string>();
                        result.Append(string.Join(" ", args));
                        i++;
                        continue;
                    }
                    if (char.IsDigit(next))
                    {
                        int startDigit = i + 1;
                        int endDigit = startDigit;
                        while (endDigit < value.Length && char.IsDigit(value[endDigit]))
                            endDigit++;

                        int argIndex = int.Parse(value[startDigit..endDigit], CultureInfo.InvariantCulture) - 1;
                        string[] args = _arguments.Count > 0 ? _arguments.Peek() : Array.Empty<string>();
                        if (argIndex >= 0 && argIndex < args.Length)
                            result.Append(args[argIndex]);

                        i = endDigit - 1;
                        continue;
                    }

                    if (char.IsLetter(next) || next == '_')
                    {
                        int startName = i + 1;
                        int endName = startName;
                        while (endName < value.Length && (char.IsLetterOrDigit(value[endName]) || value[endName] == '_'))
                            endName++;

                        string name = value[startName..endName];
                        result.Append(GetVariable(context, name));
                        i = endName - 1;
                        continue;
                    }
                }

                result.Append(c);
            }

            return result.ToString();
        }

        private string CaptureCommandOutput(CommandContext context, string commandLine)
        {
            using MemoryStream capturedStream = new();
            CommandContext subContext = context.WithStreams(standardOutput: capturedStream, isolateWorkingDirectory: true);
            _lastExitCode = subContext.ExecuteShellLine(commandLine);
            return Encoding.UTF8.GetString(capturedStream.ToArray()).TrimEnd('\r', '\n');
        }

        private static int FindMatchingParen(string value, int start)
        {
            int depth = 1;
            bool inSingle = false;
            bool inDouble = false;

            for (int i = start; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\' && !inSingle && i + 1 < value.Length)
                {
                    i++;
                    continue;
                }
                if (c == '\'' && !inDouble)
                    inSingle = !inSingle;
                else if (c == '"' && !inSingle)
                    inDouble = !inDouble;
                else if (!inSingle && !inDouble)
                {
                    if (c == '(')
                        depth++;
                    else if (c == ')')
                    {
                        depth--;
                        if (depth == 0)
                            return i;
                    }
                }
            }
            return -1;
        }

        private static int FindMatchingDoubleParen(string value, int start)
        {
            int depth = 1;
            for (int i = start; i + 1 < value.Length; i++)
            {
                if (value[i] == '(' && value[i + 1] == '(')
                {
                    depth++;
                    i++;
                }
                else if (value[i] == ')' && value[i + 1] == ')')
                {
                    depth--;
                    if (depth == 0)
                        return i;
                    i++;
                }
            }
            return -1;
        }

        private string GetVariable(CommandContext context, string name)
        {
            if (_localVariables.TryGetValue(name, out string? localVal))
                return localVal;

            return context.EnvironmentVariables.TryGet(name, out string value) ? value : string.Empty;
        }

        private static long EvaluateArithmetic(string expression)
        {
            expression = expression.Trim();
            Match match = Regex.Match(expression, @"^(-?\d+)\s*([+\-*/%])\s*(-?\d+)$");

            if (match.Success)
            {
                long a = long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                long b = long.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);

                return match.Groups[2].Value switch
                {
                    "+" => a + b,
                    "-" => a - b,
                    "*" => a * b,
                    "/" => b == 0 ? 0 : a / b,
                    "%" => b == 0 ? 0 : a % b,
                    _ => 0
                };
            }

            return long.TryParse(expression, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number) ? number : 0;
        }

        private static long ParseNumber(string value)
        {
            return long.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long number) ? number : 0;
        }

        private static bool WildcardMatch(string value, string pattern)
        {
            string regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(value, regex);
        }

        private static string UnquoteToken(string token)
        {
            if (token.Length >= 2 && ((token[0] == '"' && token[^1] == '"') || (token[0] == '\'' && token[^1] == '\'')))
                return token[1..^1];
            return token;
        }

        private static string[] SplitArguments(string value)
        {
            List<string> result = new();
            StringBuilder current = new();
            bool inSingle = false;
            bool inDouble = false;

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];

                if (c == '\\' && !inSingle && i + 1 < value.Length)
                {
                    current.Append(value[++i]);
                    continue;
                }

                if (c == '\'' && !inDouble)
                {
                    inSingle = !inSingle;
                    continue;
                }

                if (c == '"' && !inSingle)
                {
                    inDouble = !inDouble;
                    continue;
                }

                if (!inSingle && !inDouble && char.IsWhiteSpace(c))
                {
                    if (current.Length > 0)
                    {
                        result.Add(current.ToString());
                        current.Clear();
                    }
                    continue;
                }

                current.Append(c);
            }

            if (current.Length > 0)
                result.Add(current.ToString());

            return result.ToArray();
        }

        private static List<string> SplitLogical(string line)
        {
            List<string> result = new();
            StringBuilder current = new();
            bool single = false;
            bool quoted = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '\\' && !single && i + 1 < line.Length)
                {
                    current.Append(c).Append(line[++i]);
                    continue;
                }

                if (c == '\'' && !quoted)
                    single = !single;
                else if (c == '"' && !single)
                    quoted = !quoted;

                if (!single && !quoted && i + 1 < line.Length && ((c == '&' && line[i + 1] == '&') || (c == '|' && line[i + 1] == '|')))
                {
                    string cmd = current.ToString().Trim();
                    if (cmd.Length > 0)
                        result.Add(cmd);

                    current.Clear();
                    result.Add(c == '&' ? "&&" : "||");
                    i++;
                    continue;
                }

                current.Append(c);
            }

            string tail = current.ToString().Trim();
            if (tail.Length > 0)
                result.Add(tail);

            return result;
        }

        private static int FindMatchingBlock(List<PreparedScriptLine> lines, int start, int end, string opener, string closer)
        {
            int depth = 0;

            for (int i = start; i < end; i++)
            {
                string line = lines[i].Text.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;

                if (StartsWithKeyword(line, opener))
                    depth++;
                else if (line == closer || StartsWithKeyword(line, closer))
                {
                    depth--;
                    if (depth == 0)
                        return i;
                }
            }

            return -1;
        }

        private static bool StartsWithKeyword(string line, string keyword)
        {
            if (!line.StartsWith(keyword, StringComparison.Ordinal))
                return false;

            if (line.Length == keyword.Length)
                return true;

            char next = line[keyword.Length];
            return char.IsWhiteSpace(next) || next == ';' || next == '[';
        }
    }
}