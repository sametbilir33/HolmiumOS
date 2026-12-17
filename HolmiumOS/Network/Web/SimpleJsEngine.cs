using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace HolmiumOS.Network.Web
{
    public sealed class JsScriptEntry
    {
        public string? Src;
        public string Code = "";
    }

    public static class SimpleJsEngine
    {
        private static readonly Regex ScriptTagRegex = new Regex(
            @"<script\b([^>]*)>(.*?)</script\s*>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        private static readonly Regex AttrRegex = new Regex(
            @"([a-zA-Z_:][a-zA-Z0-9_:\-\.]*)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))",
            RegexOptions.Singleline);

        public static List<string> ExtractScriptSources(string html)
        {
            List<string> sources = new List<string>();
            if (string.IsNullOrEmpty(html))
                return sources;

            foreach (Match m in ScriptTagRegex.Matches(html))
            {
                string attrs = m.Groups[1].Value;
                foreach (Match am in AttrRegex.Matches(attrs))
                {
                    if (am.Groups[1].Value.Equals("src", StringComparison.OrdinalIgnoreCase))
                    {
                        string src = am.Groups[2].Success ? am.Groups[2].Value
                            : am.Groups[3].Success ? am.Groups[3].Value
                            : am.Groups[4].Value;
                        src = WebUtility.HtmlDecode(src).Trim();
                        if (!string.IsNullOrWhiteSpace(src))
                            sources.Add(src);
                    }
                }
            }

            return sources;
        }

        public static string ApplyScripts(string html, IReadOnlyList<string>? externalScripts = null)
        {
            var entries = new List<JsScriptEntry>();
            if (externalScripts != null)
            {
                foreach (string s in externalScripts)
                {
                    if (!string.IsNullOrWhiteSpace(s))
                        entries.Add(new JsScriptEntry { Code = s });
                }
            }
            return ApplyScripts(html, entries);
        }

        public static string ApplyScripts(string html, IReadOnlyList<JsScriptEntry>? externalScripts)
        {
            if (string.IsNullOrEmpty(html))
                return html;

            List<JsScriptEntry> allScripts = new List<JsScriptEntry>();
            if (externalScripts != null)
            {
                foreach (var entry in externalScripts)
                {
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.Code))
                        allScripts.Add(entry);
                }
            }

            foreach (Match m in ScriptTagRegex.Matches(html))
            {
                string attrs = m.Groups[1].Value;
                bool hasSrc = false;
                foreach (Match am in AttrRegex.Matches(attrs))
                {
                    if (am.Groups[1].Value.Equals("src", StringComparison.OrdinalIgnoreCase))
                    {
                        hasSrc = true;
                        break;
                    }
                }
                if (!hasSrc && !string.IsNullOrWhiteSpace(m.Groups[2].Value))
                    allScripts.Add(new JsScriptEntry { Code = m.Groups[2].Value });
            }

            if (allScripts.Count == 0)
                return html;

            JsDomDocument dom = new JsDomDocument(html);
            JsInterpreter interpreter = new JsInterpreter(dom);

            foreach (JsScriptEntry entry in allScripts)
            {
                try
                {
                    dom.SetCurrentScript(entry.Src);
                    List<JsToken> tokens = new JsLexer(entry.Code).Tokenize();
                    List<JsStmt> ast = new JsParser(tokens).ParseProgram();
                    interpreter.ExecuteProgram(ast);
                }
                catch
                {
                    // Bir script hata verirse diğer script'leri ve sayfa render'ını durdurma
                }
            }

            return dom.ApplyMutationsToHtml(html);
        }

        // =====================================================================
        // 1. LEXER
        // =====================================================================

        private enum TokKind
        {
            Eof, Number, String, Regex, Ident, Keyword, Punct
        }

        private sealed class JsToken
        {
            public TokKind Kind;
            public string Text = "";
            public string Flags = "";
            public double NumValue;
        }

        private sealed class JsLexer
        {
            private readonly string _src;
            private int _pos;
            private TokKind _lastKind = TokKind.Eof;
            private string _lastText = "";

            private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.Ordinal)
            {
                "var", "let", "const", "function", "return", "if", "else", "for", "in", "of",
                "while", "do", "switch", "case", "default", "break", "continue", "try", "catch",
                "finally", "throw", "new", "typeof", "instanceof", "void", "delete", "true",
                "false", "null", "undefined", "this", "async", "await"
            };

            private static readonly string[] MultiOps =
            {
                "===", "!==", ">>>", "&&=", "||=", "??=", "...", "==", "!=", "<=", ">=",
                "&&", "||", "??", "++", "--", "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=",
                "**", "<<", ">>", "=>", "?."
            };

            public JsLexer(string src)
            {
                _src = src ?? "";
            }

            public List<JsToken> Tokenize()
            {
                List<JsToken> list = new List<JsToken>();
                int n = _src.Length;

                while (_pos < n)
                {
                    char c = _src[_pos];

                    if (char.IsWhiteSpace(c))
                    {
                        _pos++;
                        continue;
                    }

                    // Tek satır yorum
                    if (c == '/' && _pos + 1 < n && _src[_pos + 1] == '/')
                    {
                        _pos += 2;
                        while (_pos < n && _src[_pos] != '\n' && _src[_pos] != '\r')
                            _pos++;
                        continue;
                    }

                    // Çok satır yorum
                    if (c == '/' && _pos + 1 < n && _src[_pos + 1] == '*')
                    {
                        _pos += 2;
                        while (_pos + 1 < n && !(_src[_pos] == '*' && _src[_pos + 1] == '/'))
                            _pos++;
                        _pos = Math.Min(n, _pos + 2);
                        continue;
                    }

                    // Regex literal (/.../flags) kontrolü
                    if (c == '/' && CanStartRegex())
                    {
                        (string pattern, string flags) = ReadRegexLiteral();
                        AddToken(list, new JsToken { Kind = TokKind.Regex, Text = pattern, Flags = flags });
                        continue;
                    }

                    // Template literal (`...${expr}...`)
                    if (c == '`')
                    {
                        ReadTemplateLiteral(list);
                        continue;
                    }

                    // String literal
                    if (c == '"' || c == '\'')
                    {
                        string str = ReadString(c);
                        AddToken(list, new JsToken { Kind = TokKind.String, Text = str });
                        continue;
                    }

                    // Number literal
                    if (char.IsDigit(c) || (c == '.' && _pos + 1 < n && char.IsDigit(_src[_pos + 1])))
                    {
                        JsToken numTok = ReadNumber();
                        AddToken(list, numTok);
                        continue;
                    }

                    // Identifier / Keyword
                    if (char.IsLetter(c) || c == '_' || c == '$')
                    {
                        int start = _pos;
                        _pos++;
                        while (_pos < n && (char.IsLetterOrDigit(_src[_pos]) || _src[_pos] == '_' || _src[_pos] == '$'))
                            _pos++;
                        string word = _src.Substring(start, _pos - start);
                        AddToken(list, new JsToken
                        {
                            Kind = Keywords.Contains(word) ? TokKind.Keyword : TokKind.Ident,
                            Text = word
                        });
                        continue;
                    }

                    // Çok karakterli operatörler
                    bool matchedOp = false;
                    foreach (string op in MultiOps)
                    {
                        if (_pos + op.Length <= n && string.Compare(_src, _pos, op, 0, op.Length, StringComparison.Ordinal) == 0)
                        {
                            _pos += op.Length;
                            AddToken(list, new JsToken { Kind = TokKind.Punct, Text = op });
                            matchedOp = true;
                            break;
                        }
                    }
                    if (matchedOp)
                        continue;

                    // Tek karakterli noktalama
                    _pos++;
                    AddToken(list, new JsToken { Kind = TokKind.Punct, Text = c.ToString() });
                }

                list.Add(new JsToken { Kind = TokKind.Eof, Text = "" });
                return list;
            }

            private void AddToken(List<JsToken> list, JsToken tok)
            {
                list.Add(tok);
                _lastKind = tok.Kind;
                _lastText = tok.Text;
            }

            private bool CanStartRegex()
            {
                if (_lastKind == TokKind.Eof) return true;
                if (_lastKind == TokKind.Keyword)
                    return _lastText == "return" || _lastText == "throw" || _lastText == "typeof"
                        || _lastText == "new" || _lastText == "in" || _lastText == "of"
                        || _lastText == "else" || _lastText == "case" || _lastText == "delete"
                        || _lastText == "void" || _lastText == "await";
                if (_lastKind == TokKind.Punct)
                    return _lastText != ")" && _lastText != "]" && _lastText != "++" && _lastText != "--";
                return false;
            }

            private (string Pattern, string Flags) ReadRegexLiteral()
            {
                _pos++; // '/'
                int patStart = _pos;
                bool inClass = false;
                while (_pos < _src.Length)
                {
                    char ch = _src[_pos++];
                    if (ch == '\\' && _pos < _src.Length) { _pos++; continue; }
                    if (ch == '[') { inClass = true; continue; }
                    if (ch == ']') { inClass = false; continue; }
                    if (ch == '/' && !inClass) break;
                }
                int patEnd = Math.Max(patStart, _pos - 1);
                string pattern = _src.Substring(patStart, patEnd - patStart);
                int flagStart = _pos;
                while (_pos < _src.Length && char.IsLetter(_src[_pos]))
                    _pos++;
                string flags = _src.Substring(flagStart, _pos - flagStart);
                return (pattern, flags);
            }

            private void ReadTemplateLiteral(List<JsToken> list)
            {
                _pos++; // '`'
                AddToken(list, new JsToken { Kind = TokKind.Punct, Text = "(" });
                bool firstPart = true;
                StringBuilder sb = new StringBuilder();

                void EmitStringPart(string s)
                {
                    if (!firstPart)
                        AddToken(list, new JsToken { Kind = TokKind.Punct, Text = "+" });
                    AddToken(list, new JsToken { Kind = TokKind.String, Text = s });
                    firstPart = false;
                }

                while (_pos < _src.Length)
                {
                    char ch = _src[_pos++];
                    if (ch == '`')
                        break;

                    if (ch == '$' && _pos < _src.Length && _src[_pos] == '{')
                    {
                        _pos++; // '{'
                        EmitStringPart(sb.ToString());
                        sb.Clear();

                        int exprStart = _pos;
                        int depth = 1;
                        while (_pos < _src.Length && depth > 0)
                        {
                            char ic = _src[_pos++];
                            if (ic == '\'' || ic == '"' || ic == '`')
                            {
                                _pos--;
                                if (ic == '`')
                                {
                                    int subDepth = 0;
                                    _pos++;
                                    while (_pos < _src.Length)
                                    {
                                        char tc = _src[_pos++];
                                        if (tc == '\\' && _pos < _src.Length) { _pos++; continue; }
                                        if (tc == '$' && _pos < _src.Length && _src[_pos] == '{') { subDepth++; _pos++; continue; }
                                        if (tc == '}' && subDepth > 0) { subDepth--; continue; }
                                        if (tc == '`' && subDepth == 0) break;
                                    }
                                }
                                else
                                {
                                    ReadString(ic);
                                }
                            }
                            else if (ic == '{') depth++;
                            else if (ic == '}') depth--;
                        }
                        int exprEnd = depth == 0 ? _pos - 1 : _pos;
                        string innerSrc = _src.Substring(exprStart, exprEnd - exprStart);
                        List<JsToken> innerTokens = new JsLexer(innerSrc).Tokenize();
                        AddToken(list, new JsToken { Kind = TokKind.Punct, Text = "+" });
                        AddToken(list, new JsToken { Kind = TokKind.Punct, Text = "(" });
                        for (int i = 0; i < innerTokens.Count - 1; i++)
                            AddToken(list, innerTokens[i]);
                        AddToken(list, new JsToken { Kind = TokKind.Punct, Text = ")" });
                        continue;
                    }

                    if (ch == '\\' && _pos < _src.Length)
                        AppendEscape(sb);
                    else
                        sb.Append(ch);
                }

                if (sb.Length > 0 || firstPart)
                    EmitStringPart(sb.ToString());

                AddToken(list, new JsToken { Kind = TokKind.Punct, Text = ")" });
            }

            private void AppendEscape(StringBuilder sb)
            {
                char esc = _src[_pos++];
                switch (esc)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case '0': sb.Append('\0'); break;
                    case '\n': break;
                    case '\r':
                        if (_pos < _src.Length && _src[_pos] == '\n') _pos++;
                        break;
                    case '\\': sb.Append('\\'); break;
                    case '\'': sb.Append('\''); break;
                    case '"': sb.Append('"'); break;
                    case '`': sb.Append('`'); break;
                    case '/': sb.Append('/'); break;
                    case 'u':
                        if (_pos < _src.Length && _src[_pos] == '{')
                        {
                            int close = _src.IndexOf('}', _pos + 1);
                            if (close > _pos + 1 && int.TryParse(_src.Substring(_pos + 1, close - _pos - 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp))
                            {
                                sb.Append(char.ConvertFromUtf32(cp));
                                _pos = close + 1;
                            }
                        }
                        else if (_pos + 4 <= _src.Length && int.TryParse(_src.Substring(_pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int uCode))
                        {
                            sb.Append((char)uCode);
                            _pos += 4;
                        }
                        break;
                    case 'x':
                        if (_pos + 2 <= _src.Length && int.TryParse(_src.Substring(_pos, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int xCode))
                        {
                            sb.Append((char)xCode);
                            _pos += 2;
                        }
                        break;
                    default:
                        sb.Append(esc);
                        break;
                }
            }

            private string ReadString(char quote)
            {
                _pos++; // açılış tırnağı
                StringBuilder sb = new StringBuilder();
                while (_pos < _src.Length)
                {
                    char ch = _src[_pos++];
                    if (ch == quote)
                        break;

                    if (ch == '\\' && _pos < _src.Length)
                        AppendEscape(sb);
                    else
                        sb.Append(ch);
                }
                return sb.ToString();
            }

            private JsToken ReadNumber()
            {
                int start = _pos;
                if (_src[_pos] == '0' && _pos + 1 < _src.Length)
                {
                    char next = _src[_pos + 1];
                    if (next == 'x' || next == 'X')
                    {
                        _pos += 2;
                        while (_pos < _src.Length && (Uri.IsHexDigit(_src[_pos]) || _src[_pos] == '_'))
                            _pos++;
                        string hex = _src.Substring(start + 2, _pos - start - 2).Replace("_", "");
                        long val = long.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long h) ? h : 0;
                        return new JsToken { Kind = TokKind.Number, Text = _src.Substring(start, _pos - start), NumValue = val };
                    }
                    if (next == 'b' || next == 'B')
                    {
                        _pos += 2;
                        while (_pos < _src.Length && (_src[_pos] == '0' || _src[_pos] == '1' || _src[_pos] == '_'))
                            _pos++;
                        string bin = _src.Substring(start + 2, _pos - start - 2).Replace("_", "");
                        long val = 0;
                        foreach (char b in bin) val = (val << 1) | (b == '1' ? 1L : 0L);
                        return new JsToken { Kind = TokKind.Number, Text = _src.Substring(start, _pos - start), NumValue = val };
                    }
                    if (next == 'o' || next == 'O')
                    {
                        _pos += 2;
                        while (_pos < _src.Length && ((_src[_pos] >= '0' && _src[_pos] <= '7') || _src[_pos] == '_'))
                            _pos++;
                        string oct = _src.Substring(start + 2, _pos - start - 2).Replace("_", "");
                        long val = 0;
                        foreach (char o in oct) val = (val << 3) | (long)(o - '0');
                        return new JsToken { Kind = TokKind.Number, Text = _src.Substring(start, _pos - start), NumValue = val };
                    }
                }

                while (_pos < _src.Length && (char.IsDigit(_src[_pos]) || _src[_pos] == '.' || _src[_pos] == '_'))
                    _pos++;

                if (_pos < _src.Length && (_src[_pos] == 'e' || _src[_pos] == 'E'))
                {
                    _pos++;
                    if (_pos < _src.Length && (_src[_pos] == '+' || _src[_pos] == '-'))
                        _pos++;
                    while (_pos < _src.Length && (char.IsDigit(_src[_pos]) || _src[_pos] == '_'))
                        _pos++;
                }

                string raw = _src.Substring(start, _pos - start);
                string clean = raw.Replace("_", "");
                double d = double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : 0;
                return new JsToken { Kind = TokKind.Number, Text = raw, NumValue = d };
            }
        }

        // =====================================================================
        // 2. AST NODES
        // =====================================================================

        private abstract class JsStmt { }
        private abstract class JsExpr { }

        private sealed class BlockStmt : JsStmt { public List<JsStmt> Body = new List<JsStmt>(); }
        private sealed class ExprStmt : JsStmt { public JsExpr Expr = null!; }
        private sealed class EmptyStmt : JsStmt { }
        private sealed class VarDeclStmt : JsStmt
        {
            public string Kind = "var";
            public List<(string Name, JsExpr? Init)> Decls = new List<(string, JsExpr?)>();
        }
        private sealed class FuncParam
        {
            public string Name = "";
            public JsExpr? DefaultValue;
            public bool IsRest;
        }
        private sealed class FuncDeclStmt : JsStmt
        {
            public string Name = "";
            public List<FuncParam> Params = new List<FuncParam>();
            public BlockStmt Body = null!;
        }
        private sealed class SwitchCase
        {
            public JsExpr? Test; // null => default
            public List<JsStmt> Consequent = new List<JsStmt>();
        }
        private sealed class SwitchStmt : JsStmt
        {
            public JsExpr Discriminant = null!;
            public List<SwitchCase> Cases = new List<SwitchCase>();
        }
        private sealed class ReturnStmt : JsStmt { public JsExpr? Value; }
        private sealed class BreakStmt : JsStmt { }
        private sealed class ContinueStmt : JsStmt { }
        private sealed class ThrowStmt : JsStmt { public JsExpr Value = null!; }
        private sealed class IfStmt : JsStmt
        {
            public JsExpr Test = null!;
            public JsStmt Consequent = null!;
            public JsStmt? Alternate;
        }
        private sealed class WhileStmt : JsStmt
        {
            public JsExpr Test = null!;
            public JsStmt Body = null!;
            public bool IsDoWhile;
        }
        private sealed class ForStmt : JsStmt
        {
            public JsStmt? Init;
            public JsExpr? Test;
            public JsExpr? Update;
            public JsStmt Body = null!;
        }
        private sealed class ForInStmt : JsStmt
        {
            public string VarName = "";
            public bool IsForOf;
            public JsExpr Right = null!;
            public JsStmt Body = null!;
        }
        private sealed class TryStmt : JsStmt
        {
            public BlockStmt Block = null!;
            public string? CatchParam;
            public BlockStmt? CatchBlock;
            public BlockStmt? FinallyBlock;
        }

        private sealed class LiteralExpr : JsExpr { public JsValue Value = JsValue.Undefined; }
        private sealed class RegexExpr : JsExpr { public string Pattern = ""; public string Flags = ""; }
        private sealed class IdentExpr : JsExpr { public string Name = ""; }
        private sealed class ThisExpr : JsExpr { }
        private sealed class SpreadExpr : JsExpr { public JsExpr Argument = null!; }
        private sealed class ArrayExpr : JsExpr { public List<JsExpr> Elements = new List<JsExpr>(); }
        private sealed class ObjectProp
        {
            public string Key = "";
            public JsExpr? ComputedKey;
            public JsExpr Value = null!;
            public bool IsSpread;
        }
        private sealed class ObjectExpr : JsExpr { public List<ObjectProp> Props = new List<ObjectProp>(); }
        private sealed class FuncExpr : JsExpr
        {
            public string? Name;
            public List<FuncParam> Params = new List<FuncParam>();
            public BlockStmt Body = null!;
        }
        private sealed class UnaryExpr : JsExpr
        {
            public string Op = "";
            public JsExpr Arg = null!;
            public bool Prefix = true;
        }
        private sealed class BinaryExpr : JsExpr
        {
            public string Op = "";
            public JsExpr Left = null!;
            public JsExpr Right = null!;
        }
        private sealed class AssignExpr : JsExpr
        {
            public string Op = "=";
            public JsExpr Left = null!;
            public JsExpr Right = null!;
        }
        private sealed class CondExpr : JsExpr
        {
            public JsExpr Test = null!;
            public JsExpr Consequent = null!;
            public JsExpr Alternate = null!;
        }
        private sealed class MemberExpr : JsExpr
        {
            public JsExpr Obj = null!;
            public JsExpr Prop = null!;
            public bool Computed;
            public bool IsOptional;
        }
        private sealed class CallExpr : JsExpr
        {
            public JsExpr Callee = null!;
            public List<JsExpr> Args = new List<JsExpr>();
            public bool IsNew;
            public bool IsOptional;
        }

        // =====================================================================
        // 3. RECURSIVE-DESCENT PARSER
        // =====================================================================

        private sealed class JsParser
        {
            private readonly List<JsToken> _tokens;
            private int _pos;

            public JsParser(List<JsToken> tokens)
            {
                _tokens = tokens;
            }

            private JsToken Peek(int offset = 0)
            {
                int idx = _pos + offset;
                return idx < _tokens.Count ? _tokens[idx] : _tokens[_tokens.Count - 1];
            }

            private JsToken Advance()
            {
                JsToken t = Peek();
                if (_pos < _tokens.Count - 1) _pos++;
                return t;
            }

            private bool Match(string text)
            {
                if (Peek().Text == text)
                {
                    Advance();
                    return true;
                }
                return false;
            }

            private void Expect(string text)
            {
                if (Peek().Text == text)
                {
                    Advance();
                    return;
                }
                throw new Exception($"Beklenen '{text}', gelen '{Peek().Text}'");
            }

            public List<JsStmt> ParseProgram()
            {
                List<JsStmt> stmts = new List<JsStmt>();
                while (Peek().Kind != TokKind.Eof)
                    stmts.Add(ParseStatement());
                return stmts;
            }

            private JsStmt ParseStatement()
            {
                JsToken t = Peek();
                if (t.Text == ";") { Advance(); return new EmptyStmt(); }
                if (t.Text == "{") return ParseBlock();
                if (t.Kind == TokKind.Keyword)
                {
                    switch (t.Text)
                    {
                        case "var":
                        case "let":
                        case "const":
                            return ParseVarDecl(consumeSemi: true);
                        case "function":
                            return ParseFuncDecl();
                        case "async":
                            if (Peek(1).Text == "function")
                            {
                                Advance();
                                return ParseFuncDecl();
                            }
                            break;
                        case "return":
                            Advance();
                            JsExpr? retVal = (Peek().Text == ";" || Peek().Text == "}" || Peek().Kind == TokKind.Eof) ? null : ParseExpression();
                            Match(";");
                            return new ReturnStmt { Value = retVal };
                        case "break":
                            Advance(); Match(";"); return new BreakStmt();
                        case "continue":
                            Advance(); Match(";"); return new ContinueStmt();
                        case "throw":
                            Advance();
                            JsExpr err = ParseExpression();
                            Match(";");
                            return new ThrowStmt { Value = err };
                        case "if":
                            return ParseIf();
                        case "switch":
                            return ParseSwitch();
                        case "while":
                            return ParseWhile();
                        case "do":
                            return ParseDoWhile();
                        case "for":
                            return ParseFor();
                        case "try":
                            return ParseTry();
                    }
                }

                JsExpr expr = ParseExpression();
                Match(";");
                return new ExprStmt { Expr = expr };
            }

            private BlockStmt ParseBlock()
            {
                Expect("{");
                BlockStmt block = new BlockStmt();
                while (Peek().Text != "}" && Peek().Kind != TokKind.Eof)
                    block.Body.Add(ParseStatement());
                Match("}");
                return block;
            }

            private VarDeclStmt ParseVarDecl(bool consumeSemi)
            {
                string kind = Advance().Text;
                VarDeclStmt stmt = new VarDeclStmt { Kind = kind };
                do
                {
                    string name = Advance().Text;
                    JsExpr? init = null;
                    if (Match("="))
                        init = ParseAssignment();
                    stmt.Decls.Add((name, init));
                } while (Match(","));

                if (consumeSemi) Match(";");
                return stmt;
            }

            private FuncDeclStmt ParseFuncDecl()
            {
                Advance(); // function
                string name = Advance().Text;
                List<FuncParam> parms = ParseParamList();
                BlockStmt body = ParseBlock();
                return new FuncDeclStmt { Name = name, Params = parms, Body = body };
            }

            private List<FuncParam> ParseParamList()
            {
                Expect("(");
                List<FuncParam> parms = new List<FuncParam>();
                while (Peek().Text != ")" && Peek().Kind != TokKind.Eof)
                {
                    bool isRest = Match("...");
                    string pName = Advance().Text;
                    JsExpr? defVal = (!isRest && Match("=")) ? ParseAssignment() : null;
                    parms.Add(new FuncParam { Name = pName, DefaultValue = defVal, IsRest = isRest });
                    if (!Match(",")) break;
                }
                Expect(")");
                return parms;
            }

            private SwitchStmt ParseSwitch()
            {
                Advance(); // switch
                Expect("(");
                JsExpr disc = ParseExpression();
                Expect(")");
                Expect("{");
                SwitchStmt sw = new SwitchStmt { Discriminant = disc };
                while (Peek().Text != "}" && Peek().Kind != TokKind.Eof)
                {
                    JsExpr? test = null;
                    if (Match("case"))
                        test = ParseExpression();
                    else if (!Match("default"))
                        break;
                    Expect(":");
                    SwitchCase sc = new SwitchCase { Test = test };
                    while (Peek().Text != "case" && Peek().Text != "default" && Peek().Text != "}" && Peek().Kind != TokKind.Eof)
                        sc.Consequent.Add(ParseStatement());
                    sw.Cases.Add(sc);
                }
                Expect("}");
                return sw;
            }

            private IfStmt ParseIf()
            {
                Advance(); // if
                Expect("(");
                JsExpr test = ParseExpression();
                Expect(")");
                JsStmt cons = ParseStatement();
                JsStmt? alt = Match("else") ? ParseStatement() : null;
                return new IfStmt { Test = test, Consequent = cons, Alternate = alt };
            }

            private WhileStmt ParseWhile()
            {
                Advance(); // while
                Expect("(");
                JsExpr test = ParseExpression();
                Expect(")");
                JsStmt body = ParseStatement();
                return new WhileStmt { Test = test, Body = body };
            }

            private WhileStmt ParseDoWhile()
            {
                Advance(); // do
                JsStmt body = ParseStatement();
                Expect("while");
                Expect("(");
                JsExpr test = ParseExpression();
                Expect(")");
                Match(";");
                return new WhileStmt { Test = test, Body = body, IsDoWhile = true };
            }

            private JsStmt ParseFor()
            {
                Advance(); // for
                Expect("(");

                // for (var k in/of obj) veya for (k in/of obj)
                if ((Peek().Text == "var" || Peek().Text == "let" || Peek().Text == "const") &&
                    (Peek(2).Text == "in" || Peek(2).Text == "of"))
                {
                    Advance(); // var/let/const
                    string varName = Advance().Text;
                    bool isOf = Advance().Text == "of";
                    JsExpr right = ParseExpression();
                    Expect(")");
                    JsStmt body = ParseStatement();
                    return new ForInStmt { VarName = varName, IsForOf = isOf, Right = right, Body = body };
                }
                if (Peek().Kind == TokKind.Ident && (Peek(1).Text == "in" || Peek(1).Text == "of"))
                {
                    string varName = Advance().Text;
                    bool isOf = Advance().Text == "of";
                    JsExpr right = ParseExpression();
                    Expect(")");
                    JsStmt body = ParseStatement();
                    return new ForInStmt { VarName = varName, IsForOf = isOf, Right = right, Body = body };
                }

                JsStmt? init = null;
                if (Peek().Text != ";")
                {
                    if (Peek().Text == "var" || Peek().Text == "let" || Peek().Text == "const")
                        init = ParseVarDecl(consumeSemi: false);
                    else
                        init = new ExprStmt { Expr = ParseExpression() };
                }
                Expect(";");

                JsExpr? test = Peek().Text == ";" ? null : ParseExpression();
                Expect(";");

                JsExpr? update = Peek().Text == ")" ? null : ParseExpression();
                Expect(")");

                JsStmt loopBody = ParseStatement();
                return new ForStmt { Init = init, Test = test, Update = update, Body = loopBody };
            }

            private TryStmt ParseTry()
            {
                Advance(); // try
                BlockStmt block = ParseBlock();
                string? catchParam = null;
                BlockStmt? catchBlock = null;
                BlockStmt? finallyBlock = null;

                if (Match("catch"))
                {
                    if (Match("("))
                    {
                        catchParam = Advance().Text;
                        Expect(")");
                    }
                    catchBlock = ParseBlock();
                }

                if (Match("finally"))
                    finallyBlock = ParseBlock();

                return new TryStmt { Block = block, CatchParam = catchParam, CatchBlock = catchBlock, FinallyBlock = finallyBlock };
            }

            private JsExpr ParseExpression()
            {
                JsExpr expr = ParseAssignment();
                while (Match(","))
                {
                    JsExpr right = ParseAssignment();
                    expr = new BinaryExpr { Op = ",", Left = expr, Right = right };
                }
                return expr;
            }

            private JsExpr ParseAssignment()
            {
                JsExpr left = ParseConditional();
                string op = Peek().Text;
                if (op == "=" || op == "+=" || op == "-=" || op == "*=" || op == "/=" || op == "%="
                    || op == "&&=" || op == "||=" || op == "??=" || op == "&=" || op == "|=" || op == "^=")
                {
                    Advance();
                    JsExpr right = ParseAssignment();
                    return new AssignExpr { Op = op, Left = left, Right = right };
                }
                return left;
            }

            private JsExpr ParseConditional()
            {
                JsExpr test = ParseNullishOr();
                if (Match("?"))
                {
                    JsExpr cons = ParseAssignment();
                    Expect(":");
                    JsExpr alt = ParseAssignment();
                    return new CondExpr { Test = test, Consequent = cons, Alternate = alt };
                }
                return test;
            }

            private JsExpr ParseNullishOr()
            {
                JsExpr left = ParseAnd();
                while (Peek().Text == "||" || Peek().Text == "??")
                {
                    string op = Advance().Text;
                    left = new BinaryExpr { Op = op, Left = left, Right = ParseAnd() };
                }
                return left;
            }

            private JsExpr ParseAnd()
            {
                JsExpr left = ParseBitOr();
                while (Match("&&"))
                    left = new BinaryExpr { Op = "&&", Left = left, Right = ParseBitOr() };
                return left;
            }

            private JsExpr ParseBitOr()
            {
                JsExpr left = ParseBitXor();
                while (Match("|"))
                    left = new BinaryExpr { Op = "|", Left = left, Right = ParseBitXor() };
                return left;
            }

            private JsExpr ParseBitXor()
            {
                JsExpr left = ParseBitAnd();
                while (Match("^"))
                    left = new BinaryExpr { Op = "^", Left = left, Right = ParseBitAnd() };
                return left;
            }

            private JsExpr ParseBitAnd()
            {
                JsExpr left = ParseEquality();
                while (Match("&"))
                    left = new BinaryExpr { Op = "&", Left = left, Right = ParseEquality() };
                return left;
            }

            private JsExpr ParseEquality()
            {
                JsExpr left = ParseRelational();
                while (Peek().Text == "==" || Peek().Text == "===" || Peek().Text == "!=" || Peek().Text == "!==")
                {
                    string op = Advance().Text;
                    left = new BinaryExpr { Op = op, Left = left, Right = ParseRelational() };
                }
                return left;
            }

            private JsExpr ParseRelational()
            {
                JsExpr left = ParseShift();
                while (Peek().Text == "<" || Peek().Text == "<=" || Peek().Text == ">" || Peek().Text == ">=" || Peek().Text == "in" || Peek().Text == "instanceof")
                {
                    string op = Advance().Text;
                    left = new BinaryExpr { Op = op, Left = left, Right = ParseShift() };
                }
                return left;
            }

            private JsExpr ParseShift()
            {
                JsExpr left = ParseAdditive();
                while (Peek().Text == "<<" || Peek().Text == ">>" || Peek().Text == ">>>")
                {
                    string op = Advance().Text;
                    left = new BinaryExpr { Op = op, Left = left, Right = ParseAdditive() };
                }
                return left;
            }

            private JsExpr ParseAdditive()
            {
                JsExpr left = ParseMultiplicative();
                while (Peek().Text == "+" || Peek().Text == "-")
                {
                    string op = Advance().Text;
                    left = new BinaryExpr { Op = op, Left = left, Right = ParseMultiplicative() };
                }
                return left;
            }

            private JsExpr ParseMultiplicative()
            {
                JsExpr left = ParseUnary();
                while (Peek().Text == "*" || Peek().Text == "/" || Peek().Text == "%" || Peek().Text == "**")
                {
                    string op = Advance().Text;
                    left = new BinaryExpr { Op = op, Left = left, Right = ParseUnary() };
                }
                return left;
            }

            private JsExpr ParseUnary()
            {
                string op = Peek().Text;
                if (op == "!" || op == "~" || op == "-" || op == "+" || op == "typeof" || op == "void" || op == "delete" || op == "await" || op == "++" || op == "--")
                {
                    Advance();
                    return new UnaryExpr { Op = op, Arg = ParseUnary(), Prefix = true };
                }
                return ParsePostfix();
            }

            private JsExpr ParsePostfix()
            {
                JsExpr expr = ParseCallMember(allowCall: true);
                if (Peek().Text == "++" || Peek().Text == "--")
                {
                    string op = Advance().Text;
                    return new UnaryExpr { Op = op, Arg = expr, Prefix = false };
                }
                return expr;
            }

            private List<JsExpr> ParseArgList()
            {
                List<JsExpr> args = new List<JsExpr>();
                while (Peek().Text != ")" && Peek().Kind != TokKind.Eof)
                {
                    if (Match("..."))
                        args.Add(new SpreadExpr { Argument = ParseAssignment() });
                    else
                        args.Add(ParseAssignment());
                    if (!Match(",")) break;
                }
                Expect(")");
                return args;
            }

            private JsExpr ParseCallMember(bool allowCall)
            {
                JsExpr expr = ParsePrimary();
                while (true)
                {
                    if (Match("."))
                    {
                        string propName = Advance().Text;
                        expr = new MemberExpr
                        {
                            Obj = expr,
                            Prop = new LiteralExpr { Value = JsValue.FromString(propName) },
                            Computed = false
                        };
                    }
                    else if (Match("?."))
                    {
                        if (Match("["))
                        {
                            JsExpr index = ParseExpression();
                            Expect("]");
                            expr = new MemberExpr { Obj = expr, Prop = index, Computed = true, IsOptional = true };
                        }
                        else if (allowCall && Match("("))
                        {
                            expr = new CallExpr { Callee = expr, Args = ParseArgList(), IsNew = false, IsOptional = true };
                        }
                        else
                        {
                            string propName = Advance().Text;
                            expr = new MemberExpr
                            {
                                Obj = expr,
                                Prop = new LiteralExpr { Value = JsValue.FromString(propName) },
                                Computed = false,
                                IsOptional = true
                            };
                        }
                    }
                    else if (Match("["))
                    {
                        JsExpr index = ParseExpression();
                        Expect("]");
                        expr = new MemberExpr { Obj = expr, Prop = index, Computed = true };
                    }
                    else if (allowCall && Match("("))
                    {
                        expr = new CallExpr { Callee = expr, Args = ParseArgList(), IsNew = false };
                    }
                    else
                    {
                        break;
                    }
                }
                return expr;
            }

            private JsExpr ParsePrimary()
            {
                JsToken t = Peek();

                if (t.Kind == TokKind.Number)
                {
                    Advance();
                    return new LiteralExpr { Value = JsValue.FromNumber(t.NumValue) };
                }
                if (t.Kind == TokKind.String)
                {
                    Advance();
                    return new LiteralExpr { Value = JsValue.FromString(t.Text) };
                }
                if (t.Kind == TokKind.Regex)
                {
                    Advance();
                    return new RegexExpr { Pattern = t.Text, Flags = t.Flags };
                }
                if (t.Text == "true") { Advance(); return new LiteralExpr { Value = JsValue.True }; }
                if (t.Text == "false") { Advance(); return new LiteralExpr { Value = JsValue.False }; }
                if (t.Text == "null") { Advance(); return new LiteralExpr { Value = JsValue.Null }; }
                if (t.Text == "undefined") { Advance(); return new LiteralExpr { Value = JsValue.Undefined }; }
                if (t.Text == "this") { Advance(); return new ThisExpr(); }

                if (t.Text == "async" && (Peek(1).Text == "function" || Peek(1).Text == "(" || (Peek(1).Kind == TokKind.Ident && Peek(2).Text == "=>")))
                {
                    Advance();
                    t = Peek();
                }

                if (t.Text == "new")
                {
                    Advance();
                    JsExpr callee = ParseCallMember(allowCall: false);
                    List<JsExpr> args = Match("(") ? ParseArgList() : new List<JsExpr>();
                    return new CallExpr { Callee = callee, Args = args, IsNew = true };
                }

                if (t.Text == "function")
                {
                    Advance();
                    string? name = (Peek().Kind == TokKind.Ident) ? Advance().Text : null;
                    List<FuncParam> parms = ParseParamList();
                    BlockStmt body = ParseBlock();
                    return new FuncExpr { Name = name, Params = parms, Body = body };
                }

                if (t.Text == "[")
                {
                    Advance();
                    ArrayExpr arr = new ArrayExpr();
                    while (Peek().Text != "]" && Peek().Kind != TokKind.Eof)
                    {
                        if (Peek().Text == ",")
                        {
                            arr.Elements.Add(new LiteralExpr { Value = JsValue.Undefined });
                            Match(",");
                            continue;
                        }
                        if (Match("..."))
                            arr.Elements.Add(new SpreadExpr { Argument = ParseAssignment() });
                        else
                            arr.Elements.Add(ParseAssignment());
                        if (!Match(",")) break;
                    }
                    Expect("]");
                    return arr;
                }

                if (t.Text == "{")
                {
                    Advance();
                    ObjectExpr obj = new ObjectExpr();
                    while (Peek().Text != "}" && Peek().Kind != TokKind.Eof)
                    {
                        if (Match("..."))
                        {
                            obj.Props.Add(new ObjectProp { IsSpread = true, Value = ParseAssignment() });
                        }
                        else if (Match("["))
                        {
                            JsExpr compKey = ParseExpression();
                            Expect("]");
                            if (Peek().Text == "(")
                            {
                                List<FuncParam> parms = ParseParamList();
                                BlockStmt body = ParseBlock();
                                obj.Props.Add(new ObjectProp { ComputedKey = compKey, Value = new FuncExpr { Params = parms, Body = body } });
                            }
                            else
                            {
                                Expect(":");
                                obj.Props.Add(new ObjectProp { ComputedKey = compKey, Value = ParseAssignment() });
                            }
                        }
                        else
                        {
                            string key = Advance().Text;
                            if (Peek().Text == "(")
                            {
                                List<FuncParam> parms = ParseParamList();
                                BlockStmt body = ParseBlock();
                                obj.Props.Add(new ObjectProp { Key = key, Value = new FuncExpr { Name = key, Params = parms, Body = body } });
                            }
                            else if (Peek().Text == "," || Peek().Text == "}")
                            {
                                obj.Props.Add(new ObjectProp { Key = key, Value = new IdentExpr { Name = key } });
                            }
                            else
                            {
                                Expect(":");
                                obj.Props.Add(new ObjectProp { Key = key, Value = ParseAssignment() });
                            }
                        }
                        if (!Match(",")) break;
                    }
                    Expect("}");
                    return obj;
                }

                if (t.Text == "(")
                {
                    // Arrow function kontrolü: (a, b) => ...
                    if (IsArrowParams())
                    {
                        List<FuncParam> parms = ParseParamList();
                        Expect("=>");
                        BlockStmt body = Peek().Text == "{"
                            ? ParseBlock()
                            : new BlockStmt { Body = new List<JsStmt> { new ReturnStmt { Value = ParseAssignment() } } };
                        return new FuncExpr { Params = parms, Body = body };
                    }

                    Advance();
                    JsExpr inner = ParseExpression();
                    Expect(")");
                    return inner;
                }

                if (t.Kind == TokKind.Ident)
                {
                    if (Peek(1).Text == "=>")
                    {
                        string pName = Advance().Text;
                        Advance(); // =>
                        BlockStmt body = Peek().Text == "{"
                            ? ParseBlock()
                            : new BlockStmt { Body = new List<JsStmt> { new ReturnStmt { Value = ParseAssignment() } } };
                        return new FuncExpr { Params = new List<FuncParam> { new FuncParam { Name = pName } }, Body = body };
                    }

                    Advance();
                    return new IdentExpr { Name = t.Text };
                }

                Advance();
                return new LiteralExpr { Value = JsValue.Undefined };
            }

            private bool IsArrowParams()
            {
                int depth = 0;
                for (int i = _pos; i < _tokens.Count; i++)
                {
                    string txt = _tokens[i].Text;
                    if (txt == "(") depth++;
                    else if (txt == ")")
                    {
                        depth--;
                        if (depth == 0)
                            return i + 1 < _tokens.Count && _tokens[i + 1].Text == "=>";
                    }
                }
                return false;
            }
        }

        // =====================================================================
        // 4. RUNTIME VALUES & ENVIRONMENT
        // =====================================================================

        private enum JsType { Undefined, Null, Boolean, Number, String, Object, Array, Function }

        private sealed class JsValue
        {
            public static readonly JsValue Undefined = new JsValue { Type = JsType.Undefined };
            public static readonly JsValue Null = new JsValue { Type = JsType.Null };
            public static readonly JsValue True = new JsValue { Type = JsType.Boolean, BoolVal = true };
            public static readonly JsValue False = new JsValue { Type = JsType.Boolean, BoolVal = false };

            public JsType Type;
            public bool BoolVal;
            public double NumVal;
            public string StrVal = "";
            public JsObject? ObjVal;
            public List<JsValue>? ArrVal;
            public JsFunction? FuncVal;

            public static JsValue FromBool(bool b) => b ? True : False;
            public static JsValue FromNumber(double d) => new JsValue { Type = JsType.Number, NumVal = d };
            public static JsValue FromString(string s) => new JsValue { Type = JsType.String, StrVal = s ?? "" };
            public static JsValue FromObject(JsObject o) => new JsValue { Type = JsType.Object, ObjVal = o };
            public static JsValue FromArray(List<JsValue> a) => new JsValue { Type = JsType.Array, ArrVal = a };
            public static JsValue FromFunc(JsFunction f) => new JsValue { Type = JsType.Function, FuncVal = f };

            public bool IsTruthy()
            {
                return Type switch
                {
                    JsType.Undefined => false,
                    JsType.Null => false,
                    JsType.Boolean => BoolVal,
                    JsType.Number => NumVal != 0 && !double.IsNaN(NumVal),
                    JsType.String => StrVal.Length > 0,
                    _ => true
                };
            }

            public double ToNumber()
            {
                return Type switch
                {
                    JsType.Undefined => double.NaN,
                    JsType.Null => 0,
                    JsType.Boolean => BoolVal ? 1 : 0,
                    JsType.Number => NumVal,
                    JsType.String => string.IsNullOrWhiteSpace(StrVal) ? 0 : (double.TryParse(StrVal.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : double.NaN),
                    _ => double.NaN
                };
            }

            public string ToJsString()
            {
                return Type switch
                {
                    JsType.Undefined => "undefined",
                    JsType.Null => "null",
                    JsType.Boolean => BoolVal ? "true" : "false",
                    JsType.Number => double.IsNaN(NumVal) ? "NaN"
                        : double.IsPositiveInfinity(NumVal) ? "Infinity"
                        : double.IsNegativeInfinity(NumVal) ? "-Infinity"
                        : (NumVal == 0 ? "0" : NumVal.ToString(CultureInfo.InvariantCulture)),
                    JsType.String => StrVal,
                    JsType.Array => ArrVal != null ? string.Join(",", ArrVal.ConvertAll(x => (x.Type == JsType.Null || x.Type == JsType.Undefined) ? "" : x.ToJsString())) : "",
                    JsType.Object => ObjVal != null ? ObjVal.ToJsString() : "[object Object]",
                    JsType.Function => "[Function]",
                    _ => ""
                };
            }
        }

        private class JsObject
        {
            public Dictionary<string, JsValue> Props = new Dictionary<string, JsValue>(StringComparer.Ordinal);
            public virtual JsValue Get(string key) => Props.TryGetValue(key, out JsValue? v) ? v : JsValue.Undefined;
            public virtual void Set(string key, JsValue val) => Props[key] = val;
            public virtual string ToJsString() => "[object Object]";
        }

        private sealed class JsRegExp : JsObject
        {
            public string Pattern { get; }
            public string Flags { get; }
            public bool Global { get; }
            public bool IgnoreCase { get; }
            public bool Multiline { get; }
            public Regex Regex { get; }

            public JsRegExp(string pattern, string flags)
            {
                Pattern = pattern ?? "";
                Flags = flags ?? "";
                Global = Flags.Contains('g');
                IgnoreCase = Flags.Contains('i');
                Multiline = Flags.Contains('m');

                RegexOptions opts = RegexOptions.ECMAScript;
                if (IgnoreCase) opts |= RegexOptions.IgnoreCase;
                if (Multiline) opts |= RegexOptions.Multiline;
                if (Flags.Contains('s')) opts |= RegexOptions.Singleline;

                try
                {
                    Regex = new Regex(Pattern, opts);
                }
                catch
                {
                    Regex = new Regex(Regex.Escape(Pattern), IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None);
                }

                Props["source"] = JsValue.FromString(Pattern);
                Props["flags"] = JsValue.FromString(Flags);
                Props["global"] = JsValue.FromBool(Global);
                Props["ignoreCase"] = JsValue.FromBool(IgnoreCase);
                Props["multiline"] = JsValue.FromBool(Multiline);
                Props["test"] = MakeNative((t, args) =>
                {
                    string input = args.Count > 0 ? args[0].ToJsString() : "";
                    return JsValue.FromBool(Regex.IsMatch(input));
                });
                Props["exec"] = MakeNative((t, args) =>
                {
                    string input = args.Count > 0 ? args[0].ToJsString() : "";
                    Match m = Regex.Match(input);
                    if (!m.Success) return JsValue.Null;
                    var list = new List<JsValue>(m.Groups.Count);
                    for (int i = 0; i < m.Groups.Count; i++)
                        list.Add(m.Groups[i].Success ? JsValue.FromString(m.Groups[i].Value) : JsValue.Undefined);
                    return JsValue.FromArray(list);
                });
            }

            public override string ToJsString() => "/" + Pattern + "/" + Flags;
        }

        private sealed class JsFunction
        {
            public string Name = "";
            public List<FuncParam> Params = new List<FuncParam>();
            public BlockStmt? Body;
            public JsEnv? Closure;
            public Func<JsValue, List<JsValue>, JsValue>? Native;
            public Dictionary<string, JsValue> Props = new Dictionary<string, JsValue>(StringComparer.Ordinal);
        }

        private sealed class JsEnv
        {
            public JsEnv? Parent;
            public bool IsFunctionScope;
            public Dictionary<string, JsValue> Vars = new Dictionary<string, JsValue>(StringComparer.Ordinal);

            public JsEnv(JsEnv? parent = null, bool isFunctionScope = false)
            {
                Parent = parent;
                IsFunctionScope = isFunctionScope;
            }

            public JsEnv GetFunctionScope()
            {
                JsEnv cur = this;
                while (!cur.IsFunctionScope && cur.Parent != null)
                    cur = cur.Parent;
                return cur;
            }

            public void Define(string name, JsValue val) => Vars[name] = val;

            public void DefineVar(string name, JsValue val) => GetFunctionScope().Vars[name] = val;

            public JsValue Get(string name)
            {
                if (Vars.TryGetValue(name, out JsValue? v)) return v;
                if (Parent != null) return Parent.Get(name);
                return JsValue.Undefined;
            }

            public void Assign(string name, JsValue val)
            {
                if (Vars.ContainsKey(name)) { Vars[name] = val; return; }
                if (Parent != null) { Parent.Assign(name, val); return; }
                Vars[name] = val;
            }
        }

        private sealed class ControlFlowException : Exception
        {
            public string Kind; // "return", "break", "continue", "throw"
            public JsValue Value;
            public ControlFlowException(string kind, JsValue val) { Kind = kind; Value = val; }
        }

        // =====================================================================
        // 5. DOM MODEL
        // =====================================================================

        private sealed class JsDomNode : JsObject
        {
            private static readonly HashSet<string> VoidTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr"
            };

            public string Tag = "";
            public bool IsTextNode;
            public string NodeText = "";
            public bool ContentReplaced;
            public JsDomNode? ParentNode;
            public List<JsDomNode> Children = new List<JsDomNode>();
            public List<JsDomNode> PrependedChildren = new List<JsDomNode>();
            public JsObject StyleObj = new JsObject();
            public Dictionary<string, string> Attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public JsDomNode()
            {
                StyleObj.Props["setProperty"] = MakeNative((t, args) =>
                {
                    if (args.Count >= 2)
                        StyleObj.Set(args[0].ToJsString(), JsValue.FromString(args[1].ToJsString()));
                    return JsValue.Undefined;
                });
                StyleObj.Props["removeProperty"] = MakeNative((t, args) =>
                {
                    if (args.Count >= 1)
                        StyleObj.Props.Remove(args[0].ToJsString());
                    return JsValue.FromString("");
                });
                Props["style"] = JsValue.FromObject(StyleObj);

                var classList = new JsObject();
                classList.Props["add"] = MakeNative((t, args) =>
                {
                    var list = GetClassTokens();
                    foreach (var a in args)
                    {
                        string cls = a.ToJsString().Trim();
                        if (!string.IsNullOrEmpty(cls) && !list.Contains(cls))
                            list.Add(cls);
                    }
                    SetClassTokens(list);
                    return JsValue.Undefined;
                });
                classList.Props["remove"] = MakeNative((t, args) =>
                {
                    var list = GetClassTokens();
                    foreach (var a in args)
                        list.RemoveAll(c => c == a.ToJsString().Trim());
                    SetClassTokens(list);
                    return JsValue.Undefined;
                });
                classList.Props["contains"] = MakeNative((t, args) =>
                {
                    if (args.Count == 0) return JsValue.False;
                    return JsValue.FromBool(GetClassTokens().Contains(args[0].ToJsString().Trim()));
                });
                classList.Props["toggle"] = MakeNative((t, args) =>
                {
                    if (args.Count == 0) return JsValue.False;
                    string cls = args[0].ToJsString().Trim();
                    var list = GetClassTokens();
                    bool has = list.Contains(cls);
                    if (has) list.RemoveAll(c => c == cls);
                    else if (!string.IsNullOrEmpty(cls)) list.Add(cls);
                    SetClassTokens(list);
                    return JsValue.FromBool(!has);
                });
                Props["classList"] = JsValue.FromObject(classList);

                Props["appendChild"] = MakeNative((t, args) =>
                {
                    if (args.Count > 0 && args[0].ObjVal is JsDomNode child)
                    {
                        DetachChild(child);
                        child.ParentNode = this;
                        Children.Add(child);
                        return args[0];
                    }
                    return JsValue.Undefined;
                });
                Props["insertBefore"] = MakeNative((t, args) =>
                {
                    if (args.Count > 0 && args[0].ObjVal is JsDomNode child)
                    {
                        DetachChild(child);
                        child.ParentNode = this;
                        JsDomNode? refNode = args.Count > 1 ? args[1].ObjVal as JsDomNode : null;
                        if (refNode != null)
                        {
                            int idx = Children.IndexOf(refNode);
                            if (idx >= 0)
                            {
                                Children.Insert(idx, child);
                                if (idx == 0) PrependedChildren.Insert(0, child);
                                return args[0];
                            }
                            int pIdx = PrependedChildren.IndexOf(refNode);
                            if (pIdx >= 0)
                            {
                                PrependedChildren.Insert(pIdx, child);
                                Children.Insert(0, child);
                                return args[0];
                            }
                        }
                        if (refNode == null && Children.Count == 0)
                        {
                            Children.Add(child);
                            PrependedChildren.Add(child);
                        }
                        else
                        {
                            Children.Add(child);
                        }
                        return args[0];
                    }
                    return JsValue.Undefined;
                });
                Props["append"] = MakeNative((t, args) =>
                {
                    foreach (var a in args)
                    {
                        if (a.ObjVal is JsDomNode child)
                        {
                            DetachChild(child);
                            child.ParentNode = this;
                            Children.Add(child);
                        }
                        else
                        {
                            var txt = new JsDomNode { IsTextNode = true, NodeText = a.ToJsString(), ParentNode = this };
                            Children.Add(txt);
                        }
                    }
                    return JsValue.Undefined;
                });
                Props["prepend"] = MakeNative((t, args) =>
                {
                    for (int i = args.Count - 1; i >= 0; i--)
                    {
                        var a = args[i];
                        JsDomNode node = a.ObjVal is JsDomNode c ? c : new JsDomNode { IsTextNode = true, NodeText = a.ToJsString() };
                        DetachChild(node);
                        node.ParentNode = this;
                        Children.Insert(0, node);
                        PrependedChildren.Insert(0, node);
                    }
                    return JsValue.Undefined;
                });
                Props["removeChild"] = MakeNative((t, args) =>
                {
                    if (args.Count > 0 && args[0].ObjVal is JsDomNode child && Children.Remove(child))
                    {
                        PrependedChildren.Remove(child);
                        child.ParentNode = null;
                        return args[0];
                    }
                    return JsValue.Undefined;
                });
                Props["remove"] = MakeNative((t, args) =>
                {
                    if (ParentNode != null)
                    {
                        ParentNode.Children.Remove(this);
                        ParentNode.PrependedChildren.Remove(this);
                        ParentNode = null;
                    }
                    return JsValue.Undefined;
                });
                Props["setAttribute"] = MakeNative((t, args) =>
                {
                    if (args.Count >= 2)
                        Attributes[args[0].ToJsString()] = args[1].ToJsString();
                    return JsValue.Undefined;
                });
                Props["getAttribute"] = MakeNative((t, args) =>
                {
                    if (args.Count >= 1 && Attributes.TryGetValue(args[0].ToJsString(), out string? val))
                        return JsValue.FromString(val);
                    return JsValue.Null;
                });
                Props["removeAttribute"] = MakeNative((t, args) =>
                {
                    if (args.Count >= 1)
                        Attributes.Remove(args[0].ToJsString());
                    return JsValue.Undefined;
                });
                Props["hasAttribute"] = MakeNative((t, args) =>
                    JsValue.FromBool(args.Count >= 1 && Attributes.ContainsKey(args[0].ToJsString())));
                Props["addEventListener"] = MakeNative((t, args) => JsValue.Undefined);
                Props["removeEventListener"] = MakeNative((t, args) => JsValue.Undefined);
                Props["scrollIntoView"] = MakeNative((t, args) => JsValue.Undefined);
                Props["getAnimations"] = MakeNative((t, args) => JsValue.FromArray(new List<JsValue>()));
                Props["querySelector"] = MakeNative((t, args) =>
                {
                    string sel = args.Count > 0 ? args[0].ToJsString() : "";
                    JsDomNode? found = FindFirstMatch(sel);
                    return found != null ? JsValue.FromObject(found) : JsValue.Null;
                });
                Props["querySelectorAll"] = MakeNative((t, args) =>
                {
                    string sel = args.Count > 0 ? args[0].ToJsString() : "";
                    var matches = new List<JsValue>();
                    CollectMatches(sel, matches);
                    return JsValue.FromArray(matches);
                });
                Props["closest"] = MakeNative((t, args) =>
                {
                    string sel = args.Count > 0 ? args[0].ToJsString() : "";
                    JsDomNode? cur = this;
                    while (cur != null)
                    {
                        if (cur.MatchesSimpleSelector(sel))
                            return JsValue.FromObject(cur);
                        cur = cur.ParentNode;
                    }
                    return JsValue.Null;
                });
            }

            private static void DetachChild(JsDomNode child)
            {
                if (child.ParentNode != null)
                {
                    child.ParentNode.Children.Remove(child);
                    child.ParentNode.PrependedChildren.Remove(child);
                    child.ParentNode = null;
                }
            }

            private List<string> GetClassTokens()
            {
                if (!Attributes.TryGetValue("class", out string? cls) || string.IsNullOrWhiteSpace(cls))
                    return new List<string>();
                return new List<string>(cls.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
            }

            private void SetClassTokens(List<string> tokens)
            {
                Attributes["class"] = string.Join(" ", tokens);
            }

            public bool MatchesSimpleSelector(string selector)
            {
                if (IsTextNode || string.IsNullOrWhiteSpace(selector)) return false;
                string s = selector.Trim();
                int spaceIdx = s.LastIndexOf(' ');
                if (spaceIdx >= 0) s = s.Substring(spaceIdx + 1).Trim();
                if (s.StartsWith("#"))
                    return Attributes.TryGetValue("id", out string? id) && string.Equals(id, s.Substring(1), StringComparison.OrdinalIgnoreCase);
                if (s.StartsWith("."))
                {
                    string targetCls = s.Substring(1);
                    return GetClassTokens().Exists(c => string.Equals(c, targetCls, StringComparison.Ordinal));
                }
                return string.Equals(Tag, s, StringComparison.OrdinalIgnoreCase);
            }

            private JsDomNode? FindFirstMatch(string selector)
            {
                foreach (var c in Children)
                {
                    if (c.MatchesSimpleSelector(selector)) return c;
                    var nested = c.FindFirstMatch(selector);
                    if (nested != null) return nested;
                }
                return null;
            }

            private void CollectMatches(string selector, List<JsValue> results)
            {
                foreach (var c in Children)
                {
                    if (c.MatchesSimpleSelector(selector))
                        results.Add(JsValue.FromObject(c));
                    c.CollectMatches(selector, results);
                }
            }

            public string GetTextContent()
            {
                if (IsTextNode || Children.Count == 0)
                    return NodeText;
                StringBuilder sb = new StringBuilder();
                if (!string.IsNullOrEmpty(NodeText))
                    sb.Append(NodeText);
                foreach (var c in Children)
                    sb.Append(c.GetTextContent());
                return sb.ToString();
            }

            public override JsValue Get(string key)
            {
                if (key == "firstChild")
                    return Children.Count > 0 ? JsValue.FromObject(Children[0]) : JsValue.Null;
                if (key == "lastChild")
                    return Children.Count > 0 ? JsValue.FromObject(Children[Children.Count - 1]) : JsValue.Null;
                if (key == "parentNode" || key == "parentElement")
                    return ParentNode != null ? JsValue.FromObject(ParentNode) : JsValue.Null;
                if (key == "children" || key == "childNodes")
                {
                    var list = new List<JsValue>(Children.Count);
                    foreach (var c in Children)
                        if (key == "childNodes" || !c.IsTextNode)
                            list.Add(JsValue.FromObject(c));
                    return JsValue.FromArray(list);
                }
                if (key == "tagName" || key == "nodeName")
                    return JsValue.FromString(IsTextNode ? "#text" : Tag.ToUpperInvariant());
                if (key == "textContent" || key == "innerText")
                    return JsValue.FromString(GetTextContent());
                if (key == "innerHTML")
                    return Props.TryGetValue("__innerHTML", out JsValue? ih) ? ih : JsValue.FromString(RenderChildrenHtml());
                if (key == "id")
                    return Attributes.TryGetValue("id", out string? id) ? JsValue.FromString(id) : JsValue.FromString("");
                if (key == "className")
                    return Attributes.TryGetValue("class", out string? cls) ? JsValue.FromString(cls) : JsValue.FromString("");
                if (key == "href")
                    return Attributes.TryGetValue("href", out string? hr) ? JsValue.FromString(hr) : JsValue.FromString("");
                if (key == "src")
                    return Attributes.TryGetValue("src", out string? sr) ? JsValue.FromString(sr) : JsValue.FromString("");
                if (key == "lang")
                    return Attributes.TryGetValue("lang", out string? lg) ? JsValue.FromString(lg) : JsValue.FromString("en");
                return base.Get(key);
            }

            public override void Set(string key, JsValue val)
            {
                string s = val.ToJsString();
                if (key == "textContent" || key == "innerText")
                {
                    NodeText = s;
                    Children.Clear();
                    PrependedChildren.Clear();
                    Props.Remove("__innerHTML");
                    ContentReplaced = true;
                    return;
                }
                if (key == "innerHTML")
                {
                    Props["__innerHTML"] = val;
                    NodeText = "";
                    Children.Clear();
                    PrependedChildren.Clear();
                    ContentReplaced = true;
                    return;
                }
                if (key == "id") { Attributes["id"] = s; return; }
                if (key == "className") { Attributes["class"] = s; return; }
                if (key == "href") { Attributes["href"] = s; return; }
                if (key == "src") { Attributes["src"] = s; return; }
                if (key == "target") { Attributes["target"] = s; return; }
                if (key == "rel") { Attributes["rel"] = s; return; }
                if (key == "lang") { Attributes["lang"] = s; return; }
                base.Set(key, val);
            }

            private static string ToCssPropertyName(string jsName)
            {
                if (jsName.StartsWith("--", StringComparison.Ordinal) || jsName.Contains('-'))
                    return jsName;
                StringBuilder sb = new StringBuilder(jsName.Length + 4);
                foreach (char ch in jsName)
                {
                    if (char.IsUpper(ch))
                    {
                        sb.Append('-').Append(char.ToLowerInvariant(ch));
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                }
                return sb.ToString();
            }

            public string RenderChildrenHtml()
            {
                StringBuilder sb = new StringBuilder();
                if (Props.TryGetValue("__innerHTML", out JsValue? rawHtml))
                    sb.Append(rawHtml.ToJsString());
                else if (!string.IsNullOrEmpty(NodeText))
                    sb.Append(WebUtility.HtmlEncode(NodeText));
                foreach (JsDomNode child in Children)
                    sb.Append(child.ToHtml());
                return sb.ToString();
            }

            public string ToHtml()
            {
                if (IsTextNode)
                    return WebUtility.HtmlEncode(NodeText);

                StringBuilder sb = new StringBuilder();
                sb.Append('<').Append(Tag);
                foreach (var kv in Attributes)
                    sb.Append(' ').Append(kv.Key).Append("=\"").Append(WebUtility.HtmlEncode(kv.Value)).Append('"');

                bool hasStyle = false;
                foreach (var skv in StyleObj.Props)
                {
                    if (skv.Value.Type == JsType.Function) continue;
                    if (!hasStyle) { sb.Append(" style=\""); hasStyle = true; }
                    sb.Append(ToCssPropertyName(skv.Key)).Append(':').Append(WebUtility.HtmlEncode(skv.Value.ToJsString())).Append(';');
                }
                if (hasStyle) sb.Append('"');
                sb.Append('>');

                if (VoidTags.Contains(Tag))
                    return sb.ToString();

                sb.Append(RenderChildrenHtml());
                sb.Append("</").Append(Tag).Append('>');
                return sb.ToString();
            }
        }

        private sealed class JsDomDocument : JsObject
        {
            public readonly JsDomNode Head = new JsDomNode { Tag = "head" };
            public readonly JsDomNode Body = new JsDomNode { Tag = "body" };
            public readonly JsDomNode DocumentElement = new JsDomNode { Tag = "html" };
            public readonly JsDomNode CurrentScript = new JsDomNode { Tag = "script" };
            public readonly Dictionary<string, JsDomNode> ElementsById = new Dictionary<string, JsDomNode>(StringComparer.OrdinalIgnoreCase);

            public JsDomDocument(string html)
            {
                Head.ParentNode = DocumentElement;
                Body.ParentNode = DocumentElement;
                DocumentElement.Children.Add(Head);
                DocumentElement.Children.Add(Body);

                Match htmlLang = Regex.Match(html, @"<html\b[^>]*\blang\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase);
                if (htmlLang.Success)
                    DocumentElement.Attributes["lang"] = htmlLang.Groups[1].Value;

                Props["head"] = JsValue.FromObject(Head);
                Props["body"] = JsValue.FromObject(Body);
                Props["documentElement"] = JsValue.FromObject(DocumentElement);
                Props["currentScript"] = JsValue.FromObject(CurrentScript);
                Props["readyState"] = JsValue.FromString("complete");
                Props["addEventListener"] = MakeNative((t, args) => JsValue.Undefined);
                Props["removeEventListener"] = MakeNative((t, args) => JsValue.Undefined);

                Props["createElement"] = MakeNative((t, args) =>
                {
                    string tag = args.Count > 0 ? args[0].ToJsString().ToLowerInvariant() : "div";
                    return JsValue.FromObject(new JsDomNode { Tag = tag });
                });

                Props["createTextNode"] = MakeNative((t, args) =>
                {
                    string text = args.Count > 0 ? args[0].ToJsString() : "";
                    return JsValue.FromObject(new JsDomNode { IsTextNode = true, NodeText = text });
                });

                Props["getElementById"] = MakeNative((t, args) =>
                {
                    if (args.Count == 0) return JsValue.Null;
                    return GetOrCreateElementById(html, args[0].ToJsString());
                });

                Props["querySelector"] = MakeNative((t, args) =>
                {
                    if (args.Count == 0) return JsValue.Null;
                    string sel = args[0].ToJsString().Trim();
                    if (sel.StartsWith("#") && sel.IndexOfAny(new[] { ' ', '.', '>', '[' }) < 0)
                        return GetOrCreateElementById(html, sel.Substring(1));
                    JsDomNode? found = DocumentElement.Get("children") is JsValue
                        ? (Head.MatchesSimpleSelector(sel) ? Head : Body.MatchesSimpleSelector(sel) ? Body : null)
                        : null;
                    if (found == null)
                    {
                        var headQ = ((JsFunction)Head.Get("querySelector").FuncVal!).Native!(JsValue.Undefined, args);
                        if (headQ.Type != JsType.Null) return headQ;
                        var bodyQ = ((JsFunction)Body.Get("querySelector").FuncVal!).Native!(JsValue.Undefined, args);
                        if (bodyQ.Type != JsType.Null) return bodyQ;
                    }
                    return found != null ? JsValue.FromObject(found) : JsValue.Null;
                });

                Props["querySelectorAll"] = MakeNative((t, args) =>
                {
                    var all = new List<JsValue>();
                    if (args.Count > 0)
                    {
                        var headAll = ((JsFunction)Head.Get("querySelectorAll").FuncVal!).Native!(JsValue.Undefined, args);
                        if (headAll.ArrVal != null) all.AddRange(headAll.ArrVal);
                        var bodyAll = ((JsFunction)Body.Get("querySelectorAll").FuncVal!).Native!(JsValue.Undefined, args);
                        if (bodyAll.ArrVal != null) all.AddRange(bodyAll.ArrVal);
                    }
                    return JsValue.FromArray(all);
                });

                Props["getElementsByTagName"] = MakeNative((t, args) =>
                    ((JsFunction)Props["querySelectorAll"].FuncVal!).Native!(JsValue.Undefined, args));
            }

            private JsValue GetOrCreateElementById(string html, string id)
            {
                if (string.IsNullOrEmpty(id)) return JsValue.Null;
                if (!ElementsById.TryGetValue(id, out JsDomNode? node))
                {
                    Match tagMatch = Regex.Match(html, $@"<([a-zA-Z0-9-]+)\b[^>]*\bid\s*=\s*[""']{Regex.Escape(id)}[""'][^>]*>", RegexOptions.IgnoreCase);
                    if (tagMatch.Success)
                    {
                        node = new JsDomNode { Tag = tagMatch.Groups[1].Value.ToLowerInvariant() };
                        node.Attributes["id"] = id;
                        ElementsById[id] = node;
                    }
                }
                return node != null ? JsValue.FromObject(node) : JsValue.Null;
            }

            public void SetCurrentScript(string? src)
            {
                if (!string.IsNullOrEmpty(src))
                    CurrentScript.Attributes["src"] = src;
                else
                    CurrentScript.Attributes.Remove("src");
            }

            public string ApplyMutationsToHtml(string html)
            {
                string result = html;

                // 1. <head> içine eklenen <style> blokları
                StringBuilder headCss = new StringBuilder();
                foreach (JsDomNode child in Head.Children)
                {
                    if (child.Tag == "style")
                    {
                        string cssText = child.GetTextContent();
                        if (!string.IsNullOrWhiteSpace(cssText))
                            headCss.AppendLine(cssText);
                    }
                }
                if (headCss.Length > 0)
                {
                    string styleTag = "<style>\n" + headCss + "</style>\n";
                    int headClose = result.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
                    if (headClose >= 0)
                        result = result.Insert(headClose, styleTag);
                    else
                    {
                        int bodyOpen = result.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
                        result = bodyOpen >= 0 ? result.Insert(bodyOpen, styleTag) : styleTag + result;
                    }
                }

                // 2. ID'ye göre hedeflenen kapsayıcılar (ör. #banner-container)
                foreach (var kv in ElementsById)
                {
                    JsDomNode node = kv.Value;
                    if (!node.ContentReplaced && node.Children.Count == 0 && !node.Props.ContainsKey("__innerHTML") && string.IsNullOrEmpty(node.NodeText))
                        continue;

                    result = ReplaceElementInnerHtmlById(result, kv.Key, node);
                }

                // 3. document.body'ye eklenen öğeler
                if (Body.Children.Count > 0)
                {
                    StringBuilder prependHtml = new StringBuilder();
                    StringBuilder appendHtml = new StringBuilder();
                    var prependedSet = new HashSet<JsDomNode>(Body.PrependedChildren);

                    foreach (JsDomNode c in Body.Children)
                    {
                        if (prependedSet.Contains(c))
                            prependHtml.AppendLine(c.ToHtml());
                        else
                            appendHtml.AppendLine(c.ToHtml());
                    }

                    if (prependHtml.Length > 0)
                    {
                        Match bodyMatch = Regex.Match(result, @"<body\b[^>]*>", RegexOptions.IgnoreCase);
                        if (bodyMatch.Success)
                            result = result.Insert(bodyMatch.Index + bodyMatch.Length, "\n" + prependHtml);
                        else
                            result = prependHtml + result;
                    }

                    if (appendHtml.Length > 0)
                    {
                        int bodyClose = result.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
                        if (bodyClose >= 0)
                            result = result.Insert(bodyClose, "\n" + appendHtml);
                        else
                            result += "\n" + appendHtml;
                    }
                }

                return result;
            }

            private static string ReplaceElementInnerHtmlById(string html, string id, JsDomNode node)
            {
                Match openMatch = Regex.Match(
                    html,
                    $@"<\s*([a-zA-Z0-9-]+)\b[^>]*\bid\s*=\s*[""']{Regex.Escape(id)}[""'][^>]*>",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (!openMatch.Success)
                    return html;

                string tag = openMatch.Groups[1].Value;
                int contentStart = openMatch.Index + openMatch.Length;
                int depth = 1;
                Regex tagToken = new Regex($@"<\s*(/?)\s*{Regex.Escape(tag)}\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                int closeStart = -1;

                foreach (Match m in tagToken.Matches(html, contentStart))
                {
                    bool isClosing = m.Groups[1].Value == "/";
                    bool isSelfClosing = !isClosing && m.Value.EndsWith("/>");
                    if (isClosing)
                    {
                        depth--;
                        if (depth == 0)
                        {
                            closeStart = m.Index;
                            break;
                        }
                    }
                    else if (!isSelfClosing)
                    {
                        depth++;
                    }
                }

                if (closeStart < 0)
                    return html;

                string replacement = node.RenderChildrenHtml();
                return html.Substring(0, contentStart) + replacement + html.Substring(closeStart);
            }
        }

        private static JsValue MakeNative(Func<JsValue, List<JsValue>, JsValue> fn)
        {
            return JsValue.FromFunc(new JsFunction { Native = fn });
        }

        // =====================================================================
        // 6. INTERPRETER
        // =====================================================================

        private sealed class JsInterpreter
        {
            private readonly JsEnv _global = new JsEnv();
            private int _stepBudget = 100_000;

            public JsInterpreter(JsDomDocument dom)
            {
                InitGlobals(dom);
            }

            private void InitGlobals(JsDomDocument dom)
            {
                _global.Define("document", JsValue.FromObject(dom));
                _global.Define("window", JsValue.FromObject(new JsObject()));
                _global.Define("undefined", JsValue.Undefined);
                _global.Define("NaN", JsValue.FromNumber(double.NaN));
                _global.Define("Infinity", JsValue.FromNumber(double.PositiveInfinity));

                var nav = new JsObject();
                nav.Set("language", JsValue.FromString("en-US"));
                nav.Set("userLanguage", JsValue.FromString("en-US"));
                _global.Define("navigator", JsValue.FromObject(nav));

                var storage = new Dictionary<string, string>(StringComparer.Ordinal);
                var ls = new JsObject();
                ls.Set("getItem", MakeNative((t, args) => args.Count > 0 && storage.TryGetValue(args[0].ToJsString(), out string? v) ? JsValue.FromString(v) : JsValue.Null));
                ls.Set("setItem", MakeNative((t, args) => { if (args.Count >= 2) storage[args[0].ToJsString()] = args[1].ToJsString(); return JsValue.Undefined; }));
                ls.Set("removeItem", MakeNative((t, args) => { if (args.Count > 0) storage.Remove(args[0].ToJsString()); return JsValue.Undefined; }));
                _global.Define("localStorage", JsValue.FromObject(ls));

                _global.Define("decodeURIComponent", MakeNative((t, args) => JsValue.FromString(args.Count > 0 ? Uri.UnescapeDataString(args[0].ToJsString()) : "")));
                _global.Define("encodeURIComponent", MakeNative((t, args) => JsValue.FromString(args.Count > 0 ? Uri.EscapeDataString(args[0].ToJsString()) : "")));
                _global.Define("Number", MakeNative((t, args) => JsValue.FromNumber(args.Count > 0 ? args[0].ToNumber() : 0)));
                _global.Define("String", MakeNative((t, args) => JsValue.FromString(args.Count > 0 ? args[0].ToJsString() : "")));
                _global.Define("Boolean", MakeNative((t, args) => JsValue.FromBool(args.Count > 0 && args[0].IsTruthy())));
                _global.Define("parseInt", MakeNative((t, args) => JsValue.FromNumber(args.Count > 0 && int.TryParse(args[0].ToJsString().Trim(), out int iv) ? iv : double.NaN)));
                _global.Define("parseFloat", MakeNative((t, args) => JsValue.FromNumber(args.Count > 0 ? args[0].ToNumber() : double.NaN)));
                _global.Define("isNaN", MakeNative((t, args) => JsValue.FromBool(args.Count == 0 || double.IsNaN(args[0].ToNumber()))));

                var mathObj = new JsObject();
                mathObj.Set("floor", MakeNative((t, args) => JsValue.FromNumber(args.Count > 0 ? Math.Floor(args[0].ToNumber()) : double.NaN)));
                mathObj.Set("ceil", MakeNative((t, args) => JsValue.FromNumber(args.Count > 0 ? Math.Ceiling(args[0].ToNumber()) : double.NaN)));
                mathObj.Set("round", MakeNative((t, args) => JsValue.FromNumber(args.Count > 0 ? Math.Round(args[0].ToNumber()) : double.NaN)));
                mathObj.Set("abs", MakeNative((t, args) => JsValue.FromNumber(args.Count > 0 ? Math.Abs(args[0].ToNumber()) : double.NaN)));
                mathObj.Set("max", MakeNative((t, args) => { double m = double.NegativeInfinity; foreach (var a in args) m = Math.Max(m, a.ToNumber()); return JsValue.FromNumber(m); }));
                mathObj.Set("min", MakeNative((t, args) => { double m = double.PositiveInfinity; foreach (var a in args) m = Math.Min(m, a.ToNumber()); return JsValue.FromNumber(m); }));
                _global.Define("Math", JsValue.FromObject(mathObj));

                var dateCtor = new JsFunction
                {
                    Native = (t, args) =>
                    {
                        DateTime dt = DateTime.UtcNow;
                        if (args.Count > 0 && DateTime.TryParse(args[0].ToJsString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTime parsed))
                            dt = parsed.ToUniversalTime();
                        long ms = new DateTimeOffset(dt).ToUnixTimeMilliseconds();
                        var dObj = new JsObject();
                        dObj.Set("getTime", MakeNative((dtThis, a) => JsValue.FromNumber(ms)));
                        return JsValue.FromObject(dObj);
                    }
                };
                var dateFnObj = JsValue.FromFunc(dateCtor);
                _global.Define("Date", dateFnObj);

                _global.Define("Array", MakeNative((t, args) =>
                {
                    int len = args.Count == 1 && args[0].Type == JsType.Number ? Math.Max(0, (int)args[0].NumVal) : 0;
                    List<JsValue> list = new List<JsValue>(len);
                    for (int i = 0; i < len; i++) list.Add(JsValue.Undefined);
                    return JsValue.FromArray(list);
                }));

                var intlObj = new JsObject();
                intlObj.Set("NumberFormat", MakeNative((t, args) =>
                {
                    string unit = "";
                    if (args.Count >= 2 && args[1].ObjVal != null)
                        unit = args[1].ObjVal.Get("unit").ToJsString();

                    string suffix = unit switch
                    {
                        "day" => "d",
                        "hour" => "h",
                        "minute" => "m",
                        "second" => "s",
                        _ => ""
                    };

                    var fmtObj = new JsObject();
                    fmtObj.Set("format", MakeNative((ft, fargs) =>
                    {
                        string num = fargs.Count > 0 ? fargs[0].ToJsString() : "0";
                        return JsValue.FromString(num + suffix);
                    }));
                    return JsValue.FromObject(fmtObj);
                }));
                _global.Define("Intl", JsValue.FromObject(intlObj));

                _global.Define("setInterval", MakeNative((t, args) =>
                {
                    if (args.Count > 0 && args[0].Type == JsType.Function)
                        InvokeFunction(args[0].FuncVal!, JsValue.Undefined, new List<JsValue>());
                    return JsValue.FromNumber(1);
                }));
                _global.Define("setTimeout", MakeNative((t, args) => JsValue.FromNumber(1)));
                _global.Define("clearInterval", MakeNative((t, args) => JsValue.Undefined));
            }

            public void ExecuteProgram(List<JsStmt> stmts)
            {
                HoistDeclarations(stmts, _global);
                foreach (JsStmt s in stmts)
                {
                    try
                    {
                        ExecStmt(s, _global);
                    }
                    catch (ControlFlowException)
                    {
                        break;
                    }
                }
            }

            private void HoistDeclarations(List<JsStmt> stmts, JsEnv env)
            {
                foreach (JsStmt s in stmts)
                {
                    if (s is FuncDeclStmt fd)
                    {
                        env.Define(fd.Name, JsValue.FromFunc(new JsFunction
                        {
                            Params = fd.Params,
                            Body = fd.Body,
                            Closure = env
                        }));
                    }
                    else if (s is VarDeclStmt vd && vd.Kind == "var")
                    {
                        foreach (var d in vd.Decls)
                            if (!env.Vars.ContainsKey(d.Name))
                                env.Define(d.Name, JsValue.Undefined);
                    }
                }
            }

            private void ExecStmt(JsStmt stmt, JsEnv env)
            {
                if (--_stepBudget <= 0)
                    throw new Exception("JS adım limiti aşıldı");

                switch (stmt)
                {
                    case EmptyStmt:
                        return;
                    case BlockStmt b:
                        {
                            JsEnv blockEnv = new JsEnv(env);
                            foreach (JsStmt s in b.Body)
                                ExecStmt(s, blockEnv);
                            return;
                        }
                    case ExprStmt es:
                        EvalExpr(es.Expr, env);
                        return;
                    case VarDeclStmt vd:
                        foreach (var d in vd.Decls)
                        {
                            JsValue val = d.Init != null ? EvalExpr(d.Init, env) : JsValue.Undefined;
                            env.Define(d.Name, val);
                        }
                        return;
                    case FuncDeclStmt fd:
                        env.Define(fd.Name, JsValue.FromFunc(new JsFunction { Params = fd.Params, Body = fd.Body, Closure = env }));
                        return;
                    case ReturnStmt rs:
                        throw new ControlFlowException("return", rs.Value != null ? EvalExpr(rs.Value, env) : JsValue.Undefined);
                    case BreakStmt:
                        throw new ControlFlowException("break", JsValue.Undefined);
                    case ContinueStmt:
                        throw new ControlFlowException("continue", JsValue.Undefined);
                    case ThrowStmt ts:
                        throw new ControlFlowException("throw", EvalExpr(ts.Value, env));
                    case IfStmt ifs:
                        if (EvalExpr(ifs.Test, env).IsTruthy())
                            ExecStmt(ifs.Consequent, env);
                        else if (ifs.Alternate != null)
                            ExecStmt(ifs.Alternate, env);
                        return;
                    case WhileStmt ws:
                        if (ws.IsDoWhile)
                        {
                            do
                            {
                                try { ExecStmt(ws.Body, env); }
                                catch (ControlFlowException cf) when (cf.Kind == "continue") { }
                                catch (ControlFlowException cf) when (cf.Kind == "break") { break; }
                            } while (EvalExpr(ws.Test, env).IsTruthy());
                        }
                        else
                        {
                            while (EvalExpr(ws.Test, env).IsTruthy())
                            {
                                try { ExecStmt(ws.Body, env); }
                                catch (ControlFlowException cf) when (cf.Kind == "continue") { }
                                catch (ControlFlowException cf) when (cf.Kind == "break") { break; }
                            }
                        }
                        return;
                    case ForStmt fs:
                        {
                            JsEnv forEnv = new JsEnv(env);
                            if (fs.Init != null) ExecStmt(fs.Init, forEnv);
                            while (fs.Test == null || EvalExpr(fs.Test, forEnv).IsTruthy())
                            {
                                try { ExecStmt(fs.Body, forEnv); }
                                catch (ControlFlowException cf) when (cf.Kind == "continue") { }
                                catch (ControlFlowException cf) when (cf.Kind == "break") { break; }
                                if (fs.Update != null) EvalExpr(fs.Update, forEnv);
                            }
                            return;
                        }
                    case ForInStmt fis:
                        {
                            JsValue target = EvalExpr(fis.Right, env);
                            if (target.ObjVal != null)
                            {
                                foreach (string k in new List<string>(target.ObjVal.Props.Keys))
                                {
                                    env.Define(fis.VarName, fis.IsForOf ? target.ObjVal.Get(k) : JsValue.FromString(k));
                                    try { ExecStmt(fis.Body, env); }
                                    catch (ControlFlowException cf) when (cf.Kind == "continue") { }
                                    catch (ControlFlowException cf) when (cf.Kind == "break") { break; }
                                }
                            }
                            else if (target.ArrVal != null)
                            {
                                for (int i = 0; i < target.ArrVal.Count; i++)
                                {
                                    env.Define(fis.VarName, fis.IsForOf ? target.ArrVal[i] : JsValue.FromString(i.ToString()));
                                    try { ExecStmt(fis.Body, env); }
                                    catch (ControlFlowException cf) when (cf.Kind == "continue") { }
                                    catch (ControlFlowException cf) when (cf.Kind == "break") { break; }
                                }
                            }
                            return;
                        }
                    case TryStmt ts:
                        {
                            try
                            {
                                ExecStmt(ts.Block, env);
                            }
                            catch (ControlFlowException cf) when (cf.Kind == "throw")
                            {
                                if (ts.CatchBlock != null)
                                {
                                    JsEnv cEnv = new JsEnv(env);
                                    if (!string.IsNullOrEmpty(ts.CatchParam))
                                        cEnv.Define(ts.CatchParam, cf.Value);
                                    ExecStmt(ts.CatchBlock, cEnv);
                                }
                            }
                            catch (Exception ex)
                            {
                                if (ts.CatchBlock != null)
                                {
                                    JsEnv cEnv = new JsEnv(env);
                                    if (!string.IsNullOrEmpty(ts.CatchParam))
                                        cEnv.Define(ts.CatchParam, JsValue.FromString(ex.Message));
                                    ExecStmt(ts.CatchBlock, cEnv);
                                }
                            }
                            finally
                            {
                                if (ts.FinallyBlock != null)
                                    ExecStmt(ts.FinallyBlock, env);
                            }
                            return;
                        }
                }
            }

            private JsValue EvalExpr(JsExpr expr, JsEnv env)
            {
                if (--_stepBudget <= 0)
                    throw new Exception("JS adım limiti aşıldı");

                switch (expr)
                {
                    case LiteralExpr le: return le.Value;
                    case IdentExpr ie: return env.Get(ie.Name);
                    case ThisExpr: return env.Get("this");
                    case ArrayExpr ae:
                        {
                            var list = new List<JsValue>(ae.Elements.Count);
                            foreach (JsExpr e in ae.Elements) list.Add(EvalExpr(e, env));
                            return JsValue.FromArray(list);
                        }
                    case ObjectExpr oe:
                        {
                            var obj = new JsObject();
                            foreach (var p in oe.Props) obj.Set(p.Key, EvalExpr(p.Value, env));
                            return JsValue.FromObject(obj);
                        }
                    case FuncExpr fe:
                        return JsValue.FromFunc(new JsFunction { Params = fe.Params, Body = fe.Body, Closure = env });
                    case UnaryExpr ue:
                        return EvalUnary(ue, env);
                    case BinaryExpr be:
                        return EvalBinary(be, env);
                    case AssignExpr ae:
                        return EvalAssign(ae, env);
                    case CondExpr ce:
                        return EvalExpr(ce.Test, env).IsTruthy() ? EvalExpr(ce.Consequent, env) : EvalExpr(ce.Alternate, env);
                    case MemberExpr me:
                        {
                            JsValue obj = EvalExpr(me.Obj, env);
                            string key = me.Computed ? EvalExpr(me.Prop, env).ToJsString() : ((LiteralExpr)me.Prop).Value.StrVal;
                            return GetMember(obj, key);
                        }
                    case CallExpr ce:
                        return EvalCall(ce, env);
                }

                return JsValue.Undefined;
            }

            private JsValue EvalUnary(UnaryExpr ue, JsEnv env)
            {
                if (ue.Op == "++" || ue.Op == "--")
                {
                    double delta = ue.Op == "++" ? 1 : -1;
                    double cur = EvalExpr(ue.Arg, env).ToNumber();
                    JsValue next = JsValue.FromNumber(cur + delta);
                    AssignToTarget(ue.Arg, next, env);
                    return ue.Prefix ? next : JsValue.FromNumber(cur);
                }

                JsValue val = EvalExpr(ue.Arg, env);
                return ue.Op switch
                {
                    "!" => JsValue.FromBool(!val.IsTruthy()),
                    "-" => JsValue.FromNumber(-val.ToNumber()),
                    "+" => JsValue.FromNumber(val.ToNumber()),
                    "void" => JsValue.Undefined,
                    "typeof" => JsValue.FromString(val.Type switch
                    {
                        JsType.Undefined => "undefined",
                        JsType.Null => "object",
                        JsType.Boolean => "boolean",
                        JsType.Number => "number",
                        JsType.String => "string",
                        JsType.Function => "function",
                        _ => "object"
                    }),
                    _ => JsValue.Undefined
                };
            }

            private JsValue EvalBinary(BinaryExpr be, JsEnv env)
            {
                if (be.Op == "&&")
                {
                    JsValue l = EvalExpr(be.Left, env);
                    return l.IsTruthy() ? EvalExpr(be.Right, env) : l;
                }
                if (be.Op == "||")
                {
                    JsValue l = EvalExpr(be.Left, env);
                    return l.IsTruthy() ? l : EvalExpr(be.Right, env);
                }
                if (be.Op == "??")
                {
                    JsValue l = EvalExpr(be.Left, env);
                    return (l.Type != JsType.Null && l.Type != JsType.Undefined) ? l : EvalExpr(be.Right, env);
                }
                if (be.Op == ",")
                {
                    EvalExpr(be.Left, env);
                    return EvalExpr(be.Right, env);
                }

                JsValue left = EvalExpr(be.Left, env);
                JsValue right = EvalExpr(be.Right, env);

                return be.Op switch
                {
                    "+" => (left.Type == JsType.String || right.Type == JsType.String)
                        ? JsValue.FromString(left.ToJsString() + right.ToJsString())
                        : JsValue.FromNumber(left.ToNumber() + right.ToNumber()),
                    "-" => JsValue.FromNumber(left.ToNumber() - right.ToNumber()),
                    "*" => JsValue.FromNumber(left.ToNumber() * right.ToNumber()),
                    "/" => JsValue.FromNumber(left.ToNumber() / right.ToNumber()),
                    "%" => JsValue.FromNumber(left.ToNumber() % right.ToNumber()),
                    "**" => JsValue.FromNumber(Math.Pow(left.ToNumber(), right.ToNumber())),
                    "<" => JsValue.FromBool(left.ToNumber() < right.ToNumber()),
                    "<=" => JsValue.FromBool(left.ToNumber() <= right.ToNumber()),
                    ">" => JsValue.FromBool(left.ToNumber() > right.ToNumber()),
                    ">=" => JsValue.FromBool(left.ToNumber() >= right.ToNumber()),
                    "===" => JsValue.FromBool(StrictEquals(left, right)),
                    "!==" => JsValue.FromBool(!StrictEquals(left, right)),
                    "==" => JsValue.FromBool(LooseEquals(left, right)),
                    "!=" => JsValue.FromBool(!LooseEquals(left, right)),
                    "in" => JsValue.FromBool(right.ObjVal != null && right.ObjVal.Props.ContainsKey(left.ToJsString())),
                    _ => JsValue.Undefined
                };
            }

            private static bool StrictEquals(JsValue a, JsValue b)
            {
                if (a.Type != b.Type) return false;
                return a.Type switch
                {
                    JsType.Undefined or JsType.Null => true,
                    JsType.Boolean => a.BoolVal == b.BoolVal,
                    JsType.Number => a.NumVal == b.NumVal,
                    JsType.String => a.StrVal == b.StrVal,
                    JsType.Object => ReferenceEquals(a.ObjVal, b.ObjVal),
                    JsType.Array => ReferenceEquals(a.ArrVal, b.ArrVal),
                    JsType.Function => ReferenceEquals(a.FuncVal, b.FuncVal),
                    _ => false
                };
            }

            private static bool LooseEquals(JsValue a, JsValue b)
            {
                if (a.Type == b.Type) return StrictEquals(a, b);
                if ((a.Type == JsType.Null && b.Type == JsType.Undefined) || (a.Type == JsType.Undefined && b.Type == JsType.Null))
                    return true;
                if (a.Type == JsType.Number || b.Type == JsType.Number)
                    return a.ToNumber() == b.ToNumber();
                return false;
            }

            private JsValue EvalAssign(AssignExpr ae, JsEnv env)
            {
                JsValue rhs = EvalExpr(ae.Right, env);
                if (ae.Op != "=")
                {
                    JsValue lhs = EvalExpr(ae.Left, env);
                    rhs = ae.Op switch
                    {
                        "+=" => (lhs.Type == JsType.String || rhs.Type == JsType.String)
                            ? JsValue.FromString(lhs.ToJsString() + rhs.ToJsString())
                            : JsValue.FromNumber(lhs.ToNumber() + rhs.ToNumber()),
                        "-=" => JsValue.FromNumber(lhs.ToNumber() - rhs.ToNumber()),
                        "*=" => JsValue.FromNumber(lhs.ToNumber() * rhs.ToNumber()),
                        "/=" => JsValue.FromNumber(lhs.ToNumber() / rhs.ToNumber()),
                        _ => rhs
                    };
                }
                AssignToTarget(ae.Left, rhs, env);
                return rhs;
            }

            private void AssignToTarget(JsExpr target, JsValue val, JsEnv env)
            {
                if (target is IdentExpr ie)
                {
                    env.Assign(ie.Name, val);
                }
                else if (target is MemberExpr me)
                {
                    JsValue obj = EvalExpr(me.Obj, env);
                    string key = me.Computed ? EvalExpr(me.Prop, env).ToJsString() : ((LiteralExpr)me.Prop).Value.StrVal;
                    if (obj.ObjVal != null)
                        obj.ObjVal.Set(key, val);
                    else if (obj.ArrVal != null && int.TryParse(key, out int idx) && idx >= 0)
                    {
                        while (obj.ArrVal.Count <= idx) obj.ArrVal.Add(JsValue.Undefined);
                        obj.ArrVal[idx] = val;
                    }
                }
            }

            private JsValue EvalCall(CallExpr ce, JsEnv env)
            {
                JsValue thisVal = JsValue.Undefined;
                JsValue fnVal;
                if (ce.Callee is MemberExpr me)
                {
                    thisVal = EvalExpr(me.Obj, env);
                    string key = me.Computed ? EvalExpr(me.Prop, env).ToJsString() : ((LiteralExpr)me.Prop).Value.StrVal;
                    fnVal = GetMember(thisVal, key);
                }
                else
                {
                    fnVal = EvalExpr(ce.Callee, env);
                }

                List<JsValue> args = new List<JsValue>(ce.Args.Count);
                foreach (JsExpr a in ce.Args) args.Add(EvalExpr(a, env));

                if (fnVal.Type != JsType.Function || fnVal.FuncVal == null)
                    return JsValue.Undefined;

                return InvokeFunction(fnVal.FuncVal, thisVal, args);
            }

            private JsValue InvokeFunction(JsFunction fn, JsValue thisVal, List<JsValue> args)
            {
                if (fn.Native != null)
                    return fn.Native(thisVal, args);

                JsEnv callEnv = new JsEnv(fn.Closure ?? _global);
                callEnv.Define("this", thisVal);
                for (int i = 0; i < fn.Params.Count; i++)
                    callEnv.Define(fn.Params[i].Name, i < args.Count ? args[i] : JsValue.Undefined);

                if (fn.Body == null) return JsValue.Undefined;

                HoistDeclarations(fn.Body.Body, callEnv);
                try
                {
                    foreach (JsStmt s in fn.Body.Body)
                        ExecStmt(s, callEnv);
                }
                catch (ControlFlowException cf) when (cf.Kind == "return")
                {
                    return cf.Value;
                }
                return JsValue.Undefined;
            }

            private JsValue GetMember(JsValue obj, string key)
            {
                if (obj.Type == JsType.Null || obj.Type == JsType.Undefined)
                    return JsValue.Undefined;

                if (obj.Type == JsType.Object && obj.ObjVal != null)
                    return obj.ObjVal.Get(key);

                if (obj.Type == JsType.String)
                    return GetStringMember(obj.StrVal, key);

                if (obj.Type == JsType.Array && obj.ArrVal != null)
                    return GetArrayMember(obj.ArrVal, key);

                return JsValue.Undefined;
            }

            private static JsValue GetStringMember(string s, string key)
            {
                if (key == "length") return JsValue.FromNumber(s.Length);
                if (key == "toLowerCase") return MakeNative((t, a) => JsValue.FromString(s.ToLowerInvariant()));
                if (key == "toUpperCase") return MakeNative((t, a) => JsValue.FromString(s.ToUpperInvariant()));
                if (key == "trim") return MakeNative((t, a) => JsValue.FromString(s.Trim()));
                if (key == "indexOf") return MakeNative((t, a) => JsValue.FromNumber(a.Count > 0 ? s.IndexOf(a[0].ToJsString(), StringComparison.Ordinal) : -1));
                if (key == "lastIndexOf") return MakeNative((t, a) => JsValue.FromNumber(a.Count > 0 ? s.LastIndexOf(a[0].ToJsString(), StringComparison.Ordinal) : -1));
                if (key == "includes") return MakeNative((t, a) => JsValue.FromBool(a.Count > 0 && s.Contains(a[0].ToJsString())));
                if (key == "startsWith") return MakeNative((t, a) => JsValue.FromBool(a.Count > 0 && s.StartsWith(a[0].ToJsString())));
                if (key == "endsWith") return MakeNative((t, a) => JsValue.FromBool(a.Count > 0 && s.EndsWith(a[0].ToJsString())));
                if (key == "charAt") return MakeNative((t, a) => { int idx = a.Count > 0 ? (int)a[0].ToNumber() : 0; return JsValue.FromString(idx >= 0 && idx < s.Length ? s[idx].ToString() : ""); });
                if (key == "substring" || key == "slice")
                {
                    return MakeNative((t, a) =>
                    {
                        int start = a.Count > 0 ? Math.Clamp((int)a[0].ToNumber(), 0, s.Length) : 0;
                        int end = a.Count > 1 ? Math.Clamp((int)a[1].ToNumber(), 0, s.Length) : s.Length;
                        if (end < start) (start, end) = (end, start);
                        return JsValue.FromString(s.Substring(start, end - start));
                    });
                }
                if (key == "split")
                {
                    return MakeNative((t, a) =>
                    {
                        string sep = a.Count > 0 ? a[0].ToJsString() : "";
                        string[] parts = string.IsNullOrEmpty(sep)
                            ? Array.ConvertAll(s.ToCharArray(), c => c.ToString())
                            : s.Split(new[] { sep }, StringSplitOptions.None);
                        var res = new List<JsValue>(parts.Length);
                        foreach (string p in parts) res.Add(JsValue.FromString(p));
                        return JsValue.FromArray(res);
                    });
                }
                if (key == "replace")
                {
                    return MakeNative((t, a) =>
                    {
                        if (a.Count < 2) return JsValue.FromString(s);
                        return JsValue.FromString(s.Replace(a[0].ToJsString(), a[1].ToJsString()));
                    });
                }
                if (int.TryParse(key, out int ci) && ci >= 0 && ci < s.Length)
                    return JsValue.FromString(s[ci].ToString());
                return JsValue.Undefined;
            }

            private static JsValue GetArrayMember(List<JsValue> arr, string key)
            {
                if (key == "length") return JsValue.FromNumber(arr.Count);
                if (key == "push") return MakeNative((t, a) => { arr.AddRange(a); return JsValue.FromNumber(arr.Count); });
                if (key == "pop") return MakeNative((t, a) => { if (arr.Count == 0) return JsValue.Undefined; var last = arr[arr.Count - 1]; arr.RemoveAt(arr.Count - 1); return last; });
                if (key == "join") return MakeNative((t, a) => { string sep = a.Count > 0 ? a[0].ToJsString() : ","; return JsValue.FromString(string.Join(sep, arr.ConvertAll(x => (x.Type == JsType.Null || x.Type == JsType.Undefined) ? "" : x.ToJsString()))); });
                if (key == "indexOf") return MakeNative((t, a) => { if (a.Count == 0) return JsValue.FromNumber(-1); for (int i = 0; i < arr.Count; i++) if (StrictEquals(arr[i], a[0])) return JsValue.FromNumber(i); return JsValue.FromNumber(-1); });
                if (int.TryParse(key, out int idx))
                    return (idx >= 0 && idx < arr.Count) ? arr[idx] : JsValue.Undefined;
                return JsValue.Undefined;
            }
        }
    }
}