using System;
using System.Collections.Generic;
using System.Text;
using HolmiumOS.GUI.Controls;

namespace Holmium
{
    public static class HmfRuntime
    {
        public static string RemoveButtonHandler(string source, string buttonName)
        {
            if (string.IsNullOrEmpty(source) || !DesignerProject.IsIdentifier(buttonName))
                return source ?? "";

            string signature = "void " + buttonName + "_Click()";
            int start = FindOutsideString(source, signature);
            if (start < 0)
                return source;

            int open = source.IndexOf('{', start + signature.Length);
            if (open < 0)
                return source;

            bool inString = false;
            bool escaped = false;
            int depth = 0;
            for (int i = open; i < source.Length; i++)
            {
                char character = source[i];
                if (inString)
                {
                    if (escaped)
                        escaped = false;
                    else if (character == '\\')
                        escaped = true;
                    else if (character == '"')
                        inString = false;
                    continue;
                }

                if (character == '"')
                {
                    inString = true;
                    continue;
                }
                if (character == '{')
                    depth++;
                else if (character == '}' && --depth == 0)
                    return source.Remove(start, i - start + 1);
            }

            return source;
        }

        private static int FindOutsideString(string source, string value)
        {
            bool inString = false;
            bool escaped = false;
            for (int i = 0; i <= source.Length - value.Length; i++)
            {
                char character = source[i];
                if (inString)
                {
                    if (escaped)
                        escaped = false;
                    else if (character == '\\')
                        escaped = true;
                    else if (character == '"')
                        inString = false;
                    continue;
                }

                if (character == '"')
                {
                    inString = true;
                    continue;
                }

                if (string.Compare(source, i, value, 0, value.Length, StringComparison.Ordinal) == 0)
                    return i;
            }

            return -1;
        }

        public static bool TryCompile(
            string source,
            IReadOnlyList<DesignerControlDefinition> controls,
            out HmfProgram program,
            out string error)
        {
            program = new HmfProgram(new Dictionary<string, List<Statement>>(StringComparer.Ordinal));
            error = "";

            if (source == null)
            {
                error = "Main.hmf is empty.";
                return false;
            }

            const string import = "using Holmium;";
            if (!source.StartsWith(import, StringComparison.Ordinal))
            {
                error = "H# source must begin with 'using Holmium;'.";
                return false;
            }

            var parser = new Parser(source, import.Length, controls);
            if (!parser.Parse(out program, out error))
                return false;

            return true;
        }

        public sealed class HmfProgram
        {
            private readonly Dictionary<string, List<Statement>> _handlers;

            internal HmfProgram(Dictionary<string, List<Statement>> handlers)
            {
                _handlers = handlers;
            }

            public void InvokeClick(string buttonName, IReadOnlyDictionary<string, Control> controls)
            {
                if (!_handlers.TryGetValue(buttonName, out List<Statement>? statements))
                    return;

                var context = new ExecutionContext(controls);
                for (int i = 0; i < statements.Count; i++)
                    statements[i].Execute(context);
            }
        }

        internal sealed class ExecutionContext
        {
            private readonly IReadOnlyDictionary<string, Control> _controls;
            private readonly Dictionary<string, string> _variables = new Dictionary<string, string>(StringComparer.Ordinal);

            public ExecutionContext(IReadOnlyDictionary<string, Control> controls)
            {
                _controls = controls;
            }

            public Control GetControl(string name)
            {
                if (!_controls.TryGetValue(name, out Control? control))
                    throw new InvalidOperationException("H# control not found at runtime: " + name);
                return control;
            }

            public string GetText(string name)
            {
                Control control = GetControl(name);
                if (control is Label label) return label.Text ?? "";
                if (control is TextBox textBox) return textBox.Text ?? "";
                if (control is Button button) return button.Text ?? "";
                throw new InvalidOperationException("H# cannot read Text from " + name + ".");
            }

            public void SetText(string name, string value)
            {
                Control control = GetControl(name);
                if (control is Label label)
                    label.Text = value;
                else if (control is TextBox textBox)
                    textBox.Text = value;
                else if (control is Button button)
                    button.Text = value;
                else
                    throw new InvalidOperationException("H# cannot set Text on " + name + ".");

                control.Invalidate();
            }

            public void AddListItem(string name, string value)
            {
                if (GetControl(name) is not ListBox listBox)
                    throw new InvalidOperationException("H# cannot add items to " + name + ".");

                listBox.AddItem(value);
                listBox.Invalidate();
            }

            public void ClearList(string name)
            {
                if (GetControl(name) is not ListBox listBox)
                    throw new InvalidOperationException("H# cannot clear " + name + ".");

                listBox.Clear();
                listBox.Invalidate();
            }

            public string GetVariable(string name)
            {
                if (!_variables.TryGetValue(name, out string? value))
                    throw new InvalidOperationException("H# variable not initialized: " + name);
                return value;
            }

            public void SetVariable(string name, string value)
            {
                _variables[name] = value;
            }
        }

        private abstract class Expression
        {
            public abstract string Evaluate(ExecutionContext context);
        }

        private sealed class StringExpression : Expression
        {
            private readonly string _value;

            public StringExpression(string value)
            {
                _value = value;
            }

            public override string Evaluate(ExecutionContext context) => _value;
        }

        private sealed class ControlTextExpression : Expression
        {
            private readonly string _controlName;

            public ControlTextExpression(string controlName)
            {
                _controlName = controlName;
            }

            public override string Evaluate(ExecutionContext context) => context.GetText(_controlName);
        }

        private sealed class VariableExpression : Expression
        {
            private readonly string _name;

            public VariableExpression(string name)
            {
                _name = name;
            }

            public override string Evaluate(ExecutionContext context) => context.GetVariable(_name);
        }

        private sealed class ConcatenateExpression : Expression
        {
            private readonly List<Expression> _parts;

            public ConcatenateExpression(List<Expression> parts)
            {
                _parts = parts;
            }

            public override string Evaluate(ExecutionContext context)
            {
                var builder = new StringBuilder();
                for (int i = 0; i < _parts.Count; i++)
                    builder.Append(_parts[i].Evaluate(context));
                return builder.ToString();
            }
        }

        internal abstract class Statement
        {
            public abstract void Execute(ExecutionContext context);
        }

        private sealed class MessageBoxStatement : Statement
        {
            private readonly Expression _message;

            public MessageBoxStatement(Expression message)
            {
                _message = message;
            }

            public override void Execute(ExecutionContext context) =>
                Dialogs.ShowMessage(_message.Evaluate(context));
        }

        private sealed class SetTextStatement : Statement
        {
            private readonly string _controlName;
            private readonly Expression _value;

            public SetTextStatement(string controlName, Expression value)
            {
                _controlName = controlName;
                _value = value;
            }

            public override void Execute(ExecutionContext context) =>
                context.SetText(_controlName, _value.Evaluate(context));
        }

        private sealed class AddListItemStatement : Statement
        {
            private readonly string _controlName;
            private readonly Expression _value;

            public AddListItemStatement(string controlName, Expression value)
            {
                _controlName = controlName;
                _value = value;
            }

            public override void Execute(ExecutionContext context) =>
                context.AddListItem(_controlName, _value.Evaluate(context));
        }

        private sealed class ClearListStatement : Statement
        {
            private readonly string _controlName;

            public ClearListStatement(string controlName)
            {
                _controlName = controlName;
            }

            public override void Execute(ExecutionContext context) => context.ClearList(_controlName);
        }

        private sealed class SetVariableStatement : Statement
        {
            private readonly string _name;
            private readonly Expression _value;

            public SetVariableStatement(string name, Expression value)
            {
                _name = name;
                _value = value;
            }

            public override void Execute(ExecutionContext context) =>
                context.SetVariable(_name, _value.Evaluate(context));
        }

        private sealed class Parser
        {
            private readonly string _source;
            private readonly Dictionary<string, string> _controlTypes = new Dictionary<string, string>(StringComparer.Ordinal);
            private int _position;

            public Parser(string source, int position, IReadOnlyList<DesignerControlDefinition> controls)
            {
                _source = source;
                _position = position;
                for (int i = 0; i < controls.Count; i++)
                    _controlTypes[controls[i].Name] = controls[i].Type;
            }

            public bool Parse(out HmfProgram program, out string error)
            {
                var handlers = new Dictionary<string, List<Statement>>(StringComparer.Ordinal);
                error = "";
                SkipWhitespace();

                while (_position < _source.Length)
                {
                    if (!ConsumeKeyword("void"))
                        return Fail("Only top-level void ButtonName_Click() event handlers are supported.", out program, out error);
                    if (!RequireWhitespace())
                        return Fail("Expected a method name after 'void'.", out program, out error);

                    string methodName = ReadIdentifier();
                    const string suffix = "_Click";
                    if (methodName.Length <= suffix.Length ||
                        !methodName.EndsWith(suffix, StringComparison.Ordinal))
                        return Fail("Event methods must use the ButtonName_Click naming pattern.", out program, out error);

                    string controlName = methodName.Substring(0, methodName.Length - suffix.Length);
                    if (!_controlTypes.TryGetValue(controlName, out string? controlType) || controlType != "Button")
                        return Fail("No Button named '" + controlName + "' exists in the form.", out program, out error);
                    if (handlers.ContainsKey(controlName))
                        return Fail("Duplicate click handler for " + controlName + ".", out program, out error);

                    SkipWhitespace();
                    if (!Consume("("))
                        return Fail("Expected '()' after " + methodName + ".", out program, out error);
                    SkipWhitespace();
                    if (!Consume(")"))
                        return Fail("Event handlers do not accept parameters.", out program, out error);
                    SkipWhitespace();
                    if (!Consume("{"))
                        return Fail("Expected '{' to begin " + methodName + ".", out program, out error);

                    var statements = new List<Statement>();
                    var declaredVariables = new HashSet<string>(StringComparer.Ordinal);
                    while (true)
                    {
                        SkipWhitespace();
                        if (Consume("}"))
                            break;
                        if (_position >= _source.Length)
                            return Fail("Missing '}' at the end of " + methodName + ".", out program, out error);
                        if (!TryParseStatement(declaredVariables, out Statement? statement, out error))
                        {
                            program = new HmfProgram(handlers);
                            return false;
                        }

                        statements.Add(statement);
                    }

                    handlers.Add(controlName, statements);
                    SkipWhitespace();
                }

                program = new HmfProgram(handlers);
                return true;
            }

            private bool TryParseStatement(
                HashSet<string> declaredVariables,
                out Statement? statement,
                out string error)
            {
                statement = null;
                error = "";

                if (ConsumeKeyword("MessageBox"))
                {
                    SkipWhitespace();
                    if (!Consume("("))
                        return Fail("Expected '(' after MessageBox.", out error);
                    if (!TryParseExpression(declaredVariables, out Expression? message, out error))
                        return false;
                    SkipWhitespace();
                    if (!Consume(")"))
                        return Fail("Expected ')' after the MessageBox text.", out error);
                    SkipWhitespace();
                    if (!Consume(";"))
                        return Fail("Expected ';' after MessageBox.", out error);
                    statement = new MessageBoxStatement(message);
                    return true;
                }

                if (ConsumeKeyword("string"))
                {
                    if (!RequireWhitespace())
                        return Fail("Expected a variable name after 'string'.", out error);
                    string variableName = ReadIdentifier();
                    if (!DesignerProject.IsIdentifier(variableName))
                        return Fail("Invalid H# variable name.", out error);
                    if (declaredVariables.Contains(variableName))
                        return Fail("The H# variable '" + variableName + "' is already declared in this handler.", out error);
                    SkipWhitespace();
                    if (!Consume("="))
                        return Fail("Expected '=' in the string declaration.", out error);
                    if (!TryParseExpression(declaredVariables, out Expression? value, out error))
                        return false;
                    SkipWhitespace();
                    if (!Consume(";"))
                        return Fail("Expected ';' after the string declaration.", out error);

                    declaredVariables.Add(variableName);
                    statement = new SetVariableStatement(variableName, value);
                    return true;
                }

                string targetName = ReadIdentifier();
                if (!DesignerProject.IsIdentifier(targetName))
                    return Fail("Expected a supported H# statement.", out error);

                SkipWhitespace();
                if (!Consume("."))
                {
                    if (!declaredVariables.Contains(targetName))
                        return Fail("Unknown H# control or variable '" + targetName + "'.", out error);
                    if (!Consume("="))
                        return Fail("Expected '=' when assigning a string variable.", out error);
                    if (!TryParseExpression(declaredVariables, out Expression? value, out error))
                        return false;
                    SkipWhitespace();
                    if (!Consume(";"))
                        return Fail("Expected ';' after the variable assignment.", out error);
                    statement = new SetVariableStatement(targetName, value);
                    return true;
                }

                SkipWhitespace();
                string memberName = ReadIdentifier();
                if (!_controlTypes.TryGetValue(targetName, out string? targetType))
                    return Fail("No control named '" + targetName + "' exists in the form.", out error);

                if (memberName == "Text")
                {
                    if (targetType != "Label" && targetType != "TextBox" && targetType != "Button")
                        return Fail(targetType + " controls do not expose a writable Text property in H#.", out error);
                    SkipWhitespace();
                    if (!Consume("="))
                        return Fail("Expected '=' after " + targetName + ".Text.", out error);
                    if (!TryParseExpression(declaredVariables, out Expression? value, out error))
                        return false;
                    SkipWhitespace();
                    if (!Consume(";"))
                        return Fail("Expected ';' after the Text assignment.", out error);
                    statement = new SetTextStatement(targetName, value);
                    return true;
                }

                if (memberName == "AddItem")
                {
                    if (targetType != "ListBox")
                        return Fail("AddItem is available only on ListBox controls.", out error);
                    SkipWhitespace();
                    if (!Consume("("))
                        return Fail("Expected '(' after " + targetName + ".AddItem.", out error);
                    if (!TryParseExpression(declaredVariables, out Expression? value, out error))
                        return false;
                    SkipWhitespace();
                    if (!Consume(")"))
                        return Fail("Expected ')' after the ListBox item.", out error);
                    SkipWhitespace();
                    if (!Consume(";"))
                        return Fail("Expected ';' after AddItem.", out error);
                    statement = new AddListItemStatement(targetName, value);
                    return true;
                }

                if (memberName == "Clear")
                {
                    if (targetType != "ListBox")
                        return Fail("Clear() is currently available only on ListBox controls.", out error);
                    SkipWhitespace();
                    if (!Consume("("))
                        return Fail("Expected '(' after " + targetName + ".Clear.", out error);
                    SkipWhitespace();
                    if (!Consume(")"))
                        return Fail("Clear() does not accept parameters.", out error);
                    SkipWhitespace();
                    if (!Consume(";"))
                        return Fail("Expected ';' after Clear().", out error);
                    statement = new ClearListStatement(targetName);
                    return true;
                }

                return Fail("Unsupported H# member '" + memberName + "'.", out error);
            }

            private bool TryParseExpression(
                HashSet<string> declaredVariables,
                out Expression? expression,
                out string error)
            {
                expression = null;
                error = "";
                var parts = new List<Expression>();
                if (!TryParseTerm(declaredVariables, out Expression? first, out error))
                    return false;
                parts.Add(first);

                while (true)
                {
                    SkipWhitespace();
                    if (!Consume("+"))
                        break;
                    if (!TryParseTerm(declaredVariables, out Expression? next, out error))
                        return false;
                    parts.Add(next);
                }

                expression = parts.Count == 1 ? parts[0] : new ConcatenateExpression(parts);
                return true;
            }

            private bool TryParseTerm(
                HashSet<string> declaredVariables,
                out Expression? expression,
                out string error)
            {
                expression = null;
                error = "";
                SkipWhitespace();

                if (_position < _source.Length && _source[_position] == '"')
                {
                    if (!TryReadString(out string value))
                        return Fail("Invalid string literal. Supported escapes are \\n, \\r, \\t, \\\\ and \\\".", out error);
                    expression = new StringExpression(value);
                    return true;
                }

                string name = ReadIdentifier();
                if (!DesignerProject.IsIdentifier(name))
                    return Fail("Expected a string value, control.Text, or string variable.", out error);

                SkipWhitespace();
                if (Consume("."))
                {
                    SkipWhitespace();
                    string propertyName = ReadIdentifier();
                    if (propertyName != "Text")
                        return Fail("H# expressions can read only a control's Text property.", out error);
                    if (!_controlTypes.TryGetValue(name, out string? controlType))
                        return Fail("No control named '" + name + "' exists in the form.", out error);
                    if (controlType != "Label" && controlType != "TextBox" && controlType != "Button")
                        return Fail(controlType + " controls do not expose a readable Text property in H#.", out error);
                    expression = new ControlTextExpression(name);
                    return true;
                }

                if (!declaredVariables.Contains(name))
                    return Fail("Unknown H# string variable '" + name + "'.", out error);
                expression = new VariableExpression(name);
                return true;
            }

            private bool TryReadString(out string value)
            {
                value = "";
                if (!Consume("\""))
                    return false;

                var builder = new StringBuilder();
                while (_position < _source.Length)
                {
                    char character = _source[_position++];
                    if (character == '"')
                    {
                        value = builder.ToString();
                        return true;
                    }

                    if (character == '\r' || character == '\n')
                        return false;

                    if (character != '\\')
                    {
                        builder.Append(character);
                        continue;
                    }

                    if (_position >= _source.Length)
                        return false;

                    char escaped = _source[_position++];
                    switch (escaped)
                    {
                        case '\\': builder.Append('\\'); break;
                        case '"': builder.Append('"'); break;
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        default: return false;
                    }
                }

                return false;
            }

            private bool ConsumeKeyword(string keyword)
            {
                if (_position + keyword.Length > _source.Length ||
                    string.Compare(_source, _position, keyword, 0, keyword.Length, StringComparison.Ordinal) != 0)
                    return false;

                int end = _position + keyword.Length;
                if (end < _source.Length && IsIdentifierCharacter(_source[end]))
                    return false;

                _position = end;
                return true;
            }

            private bool RequireWhitespace()
            {
                if (_position >= _source.Length || !char.IsWhiteSpace(_source[_position]))
                    return false;
                SkipWhitespace();
                return true;
            }

            private void SkipWhitespace()
            {
                while (_position < _source.Length && char.IsWhiteSpace(_source[_position]))
                    _position++;
            }

            private string ReadIdentifier()
            {
                int start = _position;
                while (_position < _source.Length && IsIdentifierCharacter(_source[_position]))
                    _position++;
                return _source.Substring(start, _position - start);
            }

            private bool Consume(string text)
            {
                if (_position + text.Length > _source.Length ||
                    string.Compare(_source, _position, text, 0, text.Length, StringComparison.Ordinal) != 0)
                    return false;

                _position += text.Length;
                return true;
            }

            private static bool IsIdentifierCharacter(char character) =>
                (character >= 'A' && character <= 'Z') ||
                (character >= 'a' && character <= 'z') ||
                (character >= '0' && character <= '9') ||
                character == '_';

            private static bool Fail(string message, out string error)
            {
                error = message;
                return false;
            }

            private static bool Fail(string message, out HmfProgram program, out string error)
            {
                program = new HmfProgram(new Dictionary<string, List<Statement>>(StringComparer.Ordinal));
                error = message;
                return false;
            }
        }
    }
}
