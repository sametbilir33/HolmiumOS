using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HolmiumOS.Network.Web
{
    public sealed class SelectorPart
    {
        public string? Tag; // "*" veya etiket adı veya null
        public string? Id;
        public List<string> Classes = new List<string>();
        public char? CombinatorFromParent; // null (ilk parça), ' ' (descendant), '>' (child)
    }

    public sealed class CssStyleRule
    {
        public string Selector = "";
        public List<SelectorPart> Chain = new List<SelectorPart>();
        public Dictionary<string, string> Declarations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ImportantProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int Specificity;
        public int Order;
    }

    public sealed class CssStyleSheet
    {
        public List<CssStyleRule> Rules = new List<CssStyleRule>();

        public void Merge(CssStyleSheet? other)
        {
            if (other == null || other.Rules.Count == 0)
                return;

            int nextOrder = 0;
            foreach (CssStyleRule r in Rules)
            {
                if (r.Order >= nextOrder)
                    nextOrder = r.Order + 1;
            }

            foreach (CssStyleRule r in other.Rules)
            {
                Rules.Add(new CssStyleRule
                {
                    Selector = r.Selector,
                    Chain = r.Chain,
                    Declarations = new Dictionary<string, string>(r.Declarations, StringComparer.OrdinalIgnoreCase),
                    ImportantProperties = new HashSet<string>(r.ImportantProperties, StringComparer.OrdinalIgnoreCase),
                    Specificity = r.Specificity,
                    Order = r.Order + nextOrder
                });
            }
        }
    }

    public sealed class ElementMatchContext
    {
        public string Tag = "";
        public string? Id;
        public string? ClassNames;
        public IReadOnlyList<ElementMatchContext>? Ancestors; // Kök -> ebeveyn sırası
    }

    public static class CssStyleSheetParser
    {
        public static int ViewportWidth { get; set; } = 1024;
        public static int ViewportHeight { get; set; } = 768;
        public static string MediaType { get; set; } = "screen";

        private static readonly Regex CommentRegex = new Regex(@"/\*.*?\*/", RegexOptions.Singleline);

        private static readonly string[] InheritedProperties =
        {
            "color",
            "font-size",
            "font-weight",
            "font-style",
            "font-family",
            "text-align",
            "line-height",
            "white-space"
        };

        private static readonly HashSet<string> NamedColors = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "black", "white", "red", "green", "blue", "yellow", "orange", "purple",
            "pink", "gray", "grey", "darkgray", "darkgrey", "lightgray", "lightgrey",
            "cyan", "magenta", "brown", "navy", "teal", "maroon", "olive", "silver",
            "aqua", "fuchsia", "lime", "transparent", "inherit", "currentcolor"
        };

        public static CssStyleSheet Parse(string css)
        {
            CssStyleSheet sheet = new CssStyleSheet();
            if (string.IsNullOrWhiteSpace(css))
                return sheet;

            string cleaned = CommentRegex.Replace(css, " ");
            int order = 0;
            ParseBlock(cleaned, 0, cleaned.Length, sheet, ref order, mediaActive: true);
            return sheet;
        }

        public static Dictionary<string, string> ParseDeclarations(string value)
        {
            Dictionary<string, string> props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> important = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ParseDeclarationsInternal(value, props, important);
            return props;
        }

        public static Dictionary<string, string> ResolveStyle(
            CssStyleSheet sheet,
            string tag,
            string classNames,
            Dictionary<string, string>? parentStyle = null,
            string? inlineStyle = null)
        {
            return ResolveStyle(sheet, new ElementMatchContext
            {
                Tag = tag ?? "",
                ClassNames = classNames
            }, parentStyle, inlineStyle);
        }

        public static Dictionary<string, string> ResolveStyle(
            CssStyleSheet sheet,
            ElementMatchContext element,
            Dictionary<string, string>? parentStyle = null,
            string? inlineStyle = null)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> winScore = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            // 1. Kalıtım (Inherited properties)
            if (parentStyle != null)
            {
                foreach (string prop in InheritedProperties)
                {
                    if (parentStyle.TryGetValue(prop, out string? val) && !string.IsNullOrWhiteSpace(val))
                        result[prop] = val;
                }
            }

            // 2. Eşleşen kuralları topla
            List<CssStyleRule> matching = new List<CssStyleRule>();
            if (sheet != null && sheet.Rules.Count > 0)
            {
                foreach (CssStyleRule rule in sheet.Rules)
                {
                    if (MatchesChain(rule.Chain, element))
                        matching.Add(rule);
                }
            }

            // Specificity ve sıra (Order) ile sırala
            matching.Sort((a, b) =>
            {
                int cmp = a.Specificity.CompareTo(b.Specificity);
                return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
            });

            // 3. Kuralları uygula (!important yüksek katman skoruna sahip)
            foreach (CssStyleRule rule in matching)
            {
                foreach (var kv in rule.Declarations)
                {
                    bool isImp = rule.ImportantProperties.Contains(kv.Key);
                    int score = (isImp ? 1_000_000_000 : 10_000_000) + rule.Specificity * 1000 + (rule.Order & 0x3FF);
                    ApplySingleProperty(result, winScore, kv.Key, kv.Value, score);
                }
            }

            // 4. Inline style (normal inline > normal sheet, fakat !important sheet > normal inline)
            if (!string.IsNullOrWhiteSpace(inlineStyle))
            {
                Dictionary<string, string> inlineProps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> inlineImp = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                ParseDeclarationsInternal(inlineStyle, inlineProps, inlineImp);

                int baseOrder = (sheet?.Rules.Count ?? 0) + 1;
                foreach (var kv in inlineProps)
                {
                    bool isImp = inlineImp.Contains(kv.Key);
                    int score = (isImp ? 1_500_000_000 : 500_000_000) + baseOrder;
                    ApplySingleProperty(result, winScore, kv.Key, kv.Value, score);
                }
            }

            return result;
        }

        private static void ApplySingleProperty(
            Dictionary<string, string> target,
            Dictionary<string, int> scores,
            string key,
            string value,
            int score)
        {
            if (scores.TryGetValue(key, out int prevScore) && prevScore > score)
                return;

            target[key] = value;
            scores[key] = score;
        }

        private static void ParseBlock(
            string css,
            int start,
            int end,
            CssStyleSheet sheet,
            ref int order,
            bool mediaActive)
        {
            int i = start;
            while (i < end)
            {
                while (i < end && (char.IsWhiteSpace(css[i]) || css[i] == ';'))
                    i++;

                if (i >= end)
                    break;

                // At-rule kontrolü (@media, @import, @charset, @keyframes vb.)
                if (css[i] == '@')
                {
                    int headerStart = i;
                    int braceOrSemi = FindNextOutsideQuotes(css, i, end, '{', ';');
                    if (braceOrSemi < 0)
                        break;

                    string prelude = css.Substring(headerStart, braceOrSemi - headerStart).Trim();
                    if (css[braceOrSemi] == ';')
                    {
                        // @import, @charset vb. tek satırlık at-rule
                        i = braceOrSemi + 1;
                        continue;
                    }

                    // Süslü parantez bloğu
                    int blockOpen = braceOrSemi;
                    int blockClose = FindMatchingBrace(css, blockOpen, end);
                    if (blockClose < 0)
                        break;

                    string lowerPrelude = prelude.ToLowerInvariant();
                    if (lowerPrelude.StartsWith("@media"))
                    {
                        string query = prelude.Substring(6).Trim();
                        bool matchesMedia = mediaActive && EvaluateMediaQuery(query);
                        ParseBlock(css, blockOpen + 1, blockClose, sheet, ref order, matchesMedia);
                    }
                    else if (lowerPrelude.StartsWith("@supports") || lowerPrelude.StartsWith("@layer"))
                    {
                        // Basitçe iç kuralları okumayı dene (ör. @supports (display: flex) { ... })
                        int innerStart = blockOpen + 1;
                        if (HasNestedBlock(css, innerStart, blockClose))
                            ParseBlock(css, innerStart, blockClose, sheet, ref order, mediaActive);
                    }
                    // @font-face, @keyframes vb. atlanır ve parantez dengesi korunur

                    i = blockClose + 1;
                    continue;
                }

                // Normal kural: selector { declarations }
                int openBrace = FindNextOutsideQuotes(css, i, end, '{', '}');
                if (openBrace < 0 || css[openBrace] == '}')
                {
                    i++;
                    continue;
                }

                int closeBrace = FindMatchingBrace(css, openBrace, end);
                if (closeBrace < 0)
                    break;

                string selectorList = css.Substring(i, openBrace - i).Trim();
                string body = css.Substring(openBrace + 1, closeBrace - openBrace - 1);

                if (mediaActive && !string.IsNullOrEmpty(selectorList))
                {
                    Dictionary<string, string> decls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    HashSet<string> important = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    ParseDeclarationsInternal(body, decls, important);

                    if (decls.Count > 0)
                    {
                        foreach (string rawSel in SplitTopLevel(selectorList, ','))
                        {
                            string sel = Regex.Replace(rawSel.Trim().ToLowerInvariant(), @"\s+", " ");
                            if (string.IsNullOrEmpty(sel))
                                continue;

                            if (TryParseSelectorChain(sel, out List<SelectorPart> chain, out int specificity))
                            {
                                sheet.Rules.Add(new CssStyleRule
                                {
                                    Selector = sel,
                                    Chain = chain,
                                    Declarations = new Dictionary<string, string>(decls, StringComparer.OrdinalIgnoreCase),
                                    ImportantProperties = new HashSet<string>(important, StringComparer.OrdinalIgnoreCase),
                                    Specificity = specificity,
                                    Order = order++
                                });
                            }
                        }
                    }
                }

                i = closeBrace + 1;
            }
        }

        private static bool HasNestedBlock(string css, int start, int end)
        {
            for (int i = start; i < end; i++)
            {
                if (css[i] == '{')
                    return true;
            }
            return false;
        }

        private static bool EvaluateMediaQuery(string query)
        {
            if (string.IsNullOrWhiteSpace(query) || query.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
                return true;

            foreach (string clauseRaw in SplitTopLevel(query, ','))
            {
                string clause = clauseRaw.Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(clause))
                    continue;

                bool negate = false;
                if (clause.StartsWith("not "))
                {
                    negate = true;
                    clause = clause.Substring(4).Trim();
                }
                else if (clause.StartsWith("only "))
                {
                    clause = clause.Substring(5).Trim();
                }

                string[] parts = Regex.Split(clause, @"\s+and\s+");
                bool clauseOk = true;

                foreach (string partRaw in parts)
                {
                    string part = partRaw.Trim();
                    if (string.IsNullOrEmpty(part))
                        continue;

                    if (!part.StartsWith("("))
                    {
                        // Media type kontrolü (screen, print vb.)
                        if (part != "all" && !string.Equals(part, MediaType, StringComparison.OrdinalIgnoreCase))
                        {
                            clauseOk = false;
                            break;
                        }
                        continue;
                    }

                    string inner = part.Trim('(', ')', ' ');
                    int colon = inner.IndexOf(':');
                    if (colon <= 0)
                        continue;

                    string feature = inner.Substring(0, colon).Trim();
                    string valStr = inner.Substring(colon + 1).Trim();

                    if (feature == "min-width" && TryParsePx(valStr, out double minW))
                    {
                        if (ViewportWidth < minW) { clauseOk = false; break; }
                    }
                    else if (feature == "max-width" && TryParsePx(valStr, out double maxW))
                    {
                        if (ViewportWidth > maxW) { clauseOk = false; break; }
                    }
                    else if (feature == "min-height" && TryParsePx(valStr, out double minH))
                    {
                        if (ViewportHeight < minH) { clauseOk = false; break; }
                    }
                    else if (feature == "max-height" && TryParsePx(valStr, out double maxH))
                    {
                        if (ViewportHeight > maxH) { clauseOk = false; break; }
                    }
                }

                if (negate)
                    clauseOk = !clauseOk;

                if (clauseOk)
                    return true;
            }

            return false;
        }

        private static bool TryParsePx(string input, out double px)
        {
            px = 0;
            string s = input.Trim().ToLowerInvariant();
            double factor = 1.0;

            if (s.EndsWith("px"))
                s = s.Substring(0, s.Length - 2).Trim();
            else if (s.EndsWith("rem") || s.EndsWith("em"))
            {
                factor = 16.0;
                s = s.EndsWith("rem") ? s.Substring(0, s.Length - 3).Trim() : s.Substring(0, s.Length - 2).Trim();
            }

            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double num))
            {
                px = num * factor;
                return true;
            }
            return false;
        }

        private static void ParseDeclarationsInternal(
            string body,
            Dictionary<string, string> props,
            HashSet<string> important)
        {
            if (string.IsNullOrWhiteSpace(body))
                return;

            foreach (string rawDecl in SplitTopLevel(body, ';'))
            {
                string decl = rawDecl.Trim();
                if (string.IsNullOrEmpty(decl))
                    continue;

                int colon = FindColonOutsideQuotes(decl);
                if (colon <= 0)
                    continue;

                string key = decl.Substring(0, colon).Trim().ToLowerInvariant();
                string rawVal = decl.Substring(colon + 1).Trim();
                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(rawVal))
                    continue;

                bool isImportant = false;
                if (rawVal.EndsWith("!important", StringComparison.OrdinalIgnoreCase))
                {
                    isImportant = true;
                    rawVal = rawVal.Substring(0, rawVal.Length - "!important".Length).Trim();
                }

                if (string.IsNullOrEmpty(rawVal))
                    continue;

                ExpandAndStore(props, important, key, rawVal, isImportant);
            }
        }

        private static void ExpandAndStore(
            Dictionary<string, string> props,
            HashSet<string> important,
            string key,
            string value,
            bool isImportant)
        {
            if (key == "margin" || key == "padding")
            {
                string[] parts = SplitWhitespaceOutsideQuotes(value);
                if (parts.Length == 0 || parts.Length > 4)
                    return;

                string top = parts[0];
                string right = parts.Length > 1 ? parts[1] : top;
                string bottom = parts.Length > 2 ? parts[2] : top;
                string left = parts.Length > 3 ? parts[3] : right;

                SetProp(props, important, key + "-top", top, isImportant);
                SetProp(props, important, key + "-right", right, isImportant);
                SetProp(props, important, key + "-bottom", bottom, isImportant);
                SetProp(props, important, key + "-left", left, isImportant);
                return;
            }

            if (key == "border" || key == "border-top" || key == "border-right" || key == "border-bottom" || key == "border-left")
            {
                SetProp(props, important, key, value, isImportant);
                string[] parts = SplitWhitespaceOutsideQuotes(value);
                foreach (string token in parts)
                {
                    if (LooksLikeColor(token))
                        SetProp(props, important, key + "-color", token, isImportant);
                    else if (LooksLikeLength(token) || token.Equals("thin", StringComparison.OrdinalIgnoreCase) || token.Equals("medium", StringComparison.OrdinalIgnoreCase) || token.Equals("thick", StringComparison.OrdinalIgnoreCase))
                        SetProp(props, important, key + "-width", token, isImportant);
                }
                return;
            }

            if (key == "background")
            {
                SetProp(props, important, "background", value, isImportant);
                foreach (string token in SplitWhitespaceOutsideQuotes(value))
                {
                    if (LooksLikeColor(token))
                    {
                        SetProp(props, important, "background-color", token, isImportant);
                        break;
                    }
                    if (token.StartsWith("linear-gradient(", StringComparison.OrdinalIgnoreCase)
                        || token.StartsWith("radial-gradient(", StringComparison.OrdinalIgnoreCase))
                    {
                        int open = token.IndexOf('(');
                        int close = token.LastIndexOf(')');
                        if (open >= 0 && close > open)
                        {
                            foreach (string part in token.Substring(open + 1, close - open - 1).Split(','))
                            {
                                string[] words = part.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                                if (words.Length > 0 && LooksLikeColor(words[0]))
                                {
                                    SetProp(props, important, "background-color", words[0], isImportant);
                                    break;
                                }
                            }
                        }
                        break;
                    }
                }
                return;
            }

            SetProp(props, important, key, value, isImportant);
        }

        private static void SetProp(Dictionary<string, string> props, HashSet<string> important, string key, string value, bool isImportant)
        {
            props[key] = value;
            if (isImportant)
                important.Add(key);
            else
                important.Remove(key);
        }

        private static bool LooksLikeColor(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return false;
            string t = token.Trim();
            if (t.StartsWith("#") && (t.Length == 4 || t.Length == 5 || t.Length == 7 || t.Length == 9))
                return true;
            if (t.StartsWith("rgb(", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith("rgba(", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith("hsl(", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith("hsla(", StringComparison.OrdinalIgnoreCase))
                return true;
            return NamedColors.Contains(t);
        }

        private static bool LooksLikeLength(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return false;
            string t = token.Trim().ToLowerInvariant();
            if (t == "0")
                return true;
            return Regex.IsMatch(t, @"^[+-]?\d*\.?\d+(px|em|rem|%|pt|vh|vw)$");
        }

        private static bool TryParseSelectorChain(string selector, out List<SelectorPart> chain, out int specificity)
        {
            chain = new List<SelectorPart>();
            specificity = 0;

            // Pseudo-element ve pseudo-class temizliği (ör. a:hover -> a, p::before -> p)
            string cleaned = Regex.Replace(selector, @"::?[a-zA-Z0-9_-]+(\([^)]*\))?", "");
            cleaned = Regex.Replace(cleaned, @"\s*>\s*", " > ");
            cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();

            if (string.IsNullOrEmpty(cleaned))
                return false;

            string[] tokens = cleaned.Split(' ');
            char? pendingCombinator = null;
            int idCount = 0;
            int classCount = 0;
            int tagCount = 0;

            foreach (string rawToken in tokens)
            {
                string tok = rawToken.Trim();
                if (string.IsNullOrEmpty(tok))
                    continue;

                if (tok == ">")
                {
                    if (chain.Count == 0 || pendingCombinator.HasValue)
                        return false;
                    pendingCombinator = '>';
                    continue;
                }

                if (tok == "+" || tok == "~")
                    return false;

                if (!TryParseCompoundSelector(tok, out SelectorPart part, ref idCount, ref classCount, ref tagCount))
                    return false;

                part.CombinatorFromParent = chain.Count == 0 ? null : (pendingCombinator ?? ' ');
                pendingCombinator = null;
                chain.Add(part);
            }

            if (chain.Count == 0 || pendingCombinator.HasValue)
                return false;

            specificity = idCount * 10000 + classCount * 100 + tagCount;
            return true;
        }

        private static bool TryParseCompoundSelector(string compound, out SelectorPart part, ref int ids, ref int classes, ref int tags)
        {
            part = new SelectorPart();
            int i = 0;
            int n = compound.Length;

            if (i < n && compound[i] == '*')
            {
                part.Tag = "*";
                i++;
            }
            else if (i < n && char.IsLetter(compound[i]))
            {
                int start = i;
                while (i < n && (char.IsLetterOrDigit(compound[i]) || compound[i] == '-'))
                    i++;
                part.Tag = compound.Substring(start, i - start);
                tags++;
            }

            while (i < n)
            {
                char prefix = compound[i];
                if (prefix == '#')
                {
                    i++;
                    int start = i;
                    while (i < n && (char.IsLetterOrDigit(compound[i]) || compound[i] == '-' || compound[i] == '_'))
                        i++;
                    if (i == start)
                        return false;
                    part.Id = compound.Substring(start, i - start);
                    ids++;
                }
                else if (prefix == '.')
                {
                    i++;
                    int start = i;
                    while (i < n && (char.IsLetterOrDigit(compound[i]) || compound[i] == '-' || compound[i] == '_'))
                        i++;
                    if (i == start)
                        return false;
                    part.Classes.Add(compound.Substring(start, i - start));
                    classes++;
                }
                else
                {
                    // Desteklenmeyen karakter (ör. [attr])
                    return false;
                }
            }

            return part.Tag != null || part.Id != null || part.Classes.Count > 0;
        }

        private static bool MatchesChain(List<SelectorPart> chain, ElementMatchContext element)
        {
            if (chain.Count == 0)
                return false;

            int idx = chain.Count - 1;
            if (!MatchesSimplePart(chain[idx], element))
                return false;

            if (chain.Count == 1)
                return true;

            IReadOnlyList<ElementMatchContext>? ancestors = element.Ancestors;
            if (ancestors == null || ancestors.Count == 0)
                return false;

            int ancIndex = ancestors.Count - 1;
            idx--;

            while (idx >= 0)
            {
                char combinator = chain[idx + 1].CombinatorFromParent ?? ' ';
                if (combinator == '>')
                {
                    if (ancIndex < 0 || !MatchesSimplePart(chain[idx], ancestors[ancIndex]))
                        return false;
                    ancIndex--;
                    idx--;
                }
                else
                {
                    bool found = false;
                    while (ancIndex >= 0)
                    {
                        if (MatchesSimplePart(chain[idx], ancestors[ancIndex]))
                        {
                            ancIndex--;
                            found = true;
                            break;
                        }
                        ancIndex--;
                    }
                    if (!found)
                        return false;
                    idx--;
                }
            }

            return true;
        }

        private static bool MatchesSimplePart(SelectorPart part, ElementMatchContext ctx)
        {
            if (!string.IsNullOrEmpty(part.Tag) && part.Tag != "*")
            {
                if (!string.Equals(part.Tag, ctx.Tag, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            if (!string.IsNullOrEmpty(part.Id))
            {
                if (string.IsNullOrEmpty(ctx.Id) || !string.Equals(part.Id, ctx.Id, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            if (part.Classes.Count > 0)
            {
                if (string.IsNullOrWhiteSpace(ctx.ClassNames))
                    return false;

                string[] elemClasses = ctx.ClassNames.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string reqClass in part.Classes)
                {
                    bool has = false;
                    foreach (string c in elemClasses)
                    {
                        if (string.Equals(c, reqClass, StringComparison.OrdinalIgnoreCase))
                        {
                            has = true;
                            break;
                        }
                    }
                    if (!has)
                        return false;
                }
            }

            return true;
        }

        private static List<string> SplitTopLevel(string text, char separator)
        {
            List<string> list = new List<string>();
            StringBuilder sb = new StringBuilder();
            bool inSingle = false;
            bool inDouble = false;
            int parenDepth = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\'' && !inDouble && (i == 0 || text[i - 1] != '\\'))
                    inSingle = !inSingle;
                else if (c == '"' && !inSingle && (i == 0 || text[i - 1] != '\\'))
                    inDouble = !inDouble;
                else if (!inSingle && !inDouble)
                {
                    if (c == '(') parenDepth++;
                    else if (c == ')') parenDepth = Math.Max(0, parenDepth - 1);
                    else if (c == separator && parenDepth == 0)
                    {
                        list.Add(sb.ToString());
                        sb.Clear();
                        continue;
                    }
                }
                sb.Append(c);
            }

            list.Add(sb.ToString());
            return list;
        }

        private static int FindColonOutsideQuotes(string text)
        {
            bool inSingle = false;
            bool inDouble = false;
            int parenDepth = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\'' && !inDouble && (i == 0 || text[i - 1] != '\\'))
                    inSingle = !inSingle;
                else if (c == '"' && !inSingle && (i == 0 || text[i - 1] != '\\'))
                    inDouble = !inDouble;
                else if (!inSingle && !inDouble)
                {
                    if (c == '(') parenDepth++;
                    else if (c == ')') parenDepth = Math.Max(0, parenDepth - 1);
                    else if (c == ':' && parenDepth == 0)
                        return i;
                }
            }
            return -1;
        }

        private static int FindNextOutsideQuotes(string text, int start, int end, char targetA, char targetB)
        {
            bool inSingle = false;
            bool inDouble = false;
            for (int i = start; i < end; i++)
            {
                char c = text[i];
                if (c == '\'' && !inDouble && (i == 0 || text[i - 1] != '\\'))
                    inSingle = !inSingle;
                else if (c == '"' && !inSingle && (i == 0 || text[i - 1] != '\\'))
                    inDouble = !inDouble;
                else if (!inSingle && !inDouble && (c == targetA || c == targetB))
                    return i;
            }
            return -1;
        }

        private static int FindMatchingBrace(string text, int openIndex, int end)
        {
            int depth = 0;
            bool inSingle = false;
            bool inDouble = false;

            for (int i = openIndex; i < end; i++)
            {
                char c = text[i];
                if (c == '\'' && !inDouble && (i == 0 || text[i - 1] != '\\'))
                    inSingle = !inSingle;
                else if (c == '"' && !inSingle && (i == 0 || text[i - 1] != '\\'))
                    inDouble = !inDouble;
                else if (!inSingle && !inDouble)
                {
                    if (c == '{') depth++;
                    else if (c == '}')
                    {
                        depth--;
                        if (depth == 0)
                            return i;
                    }
                }
            }
            return -1;
        }

        private static string[] SplitWhitespaceOutsideQuotes(string text)
        {
            List<string> tokens = new List<string>();
            StringBuilder sb = new StringBuilder();
            bool inSingle = false;
            bool inDouble = false;
            int parenDepth = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\'' && !inDouble && (i == 0 || text[i - 1] != '\\'))
                    inSingle = !inSingle;
                else if (c == '"' && !inSingle && (i == 0 || text[i - 1] != '\\'))
                    inDouble = !inDouble;
                else if (!inSingle && !inDouble)
                {
                    if (c == '(') parenDepth++;
                    else if (c == ')') parenDepth = Math.Max(0, parenDepth - 1);
                    else if (char.IsWhiteSpace(c) && parenDepth == 0)
                    {
                        if (sb.Length > 0)
                        {
                            tokens.Add(sb.ToString());
                            sb.Clear();
                        }
                        continue;
                    }
                }
                sb.Append(c);
            }

            if (sb.Length > 0)
                tokens.Add(sb.ToString());

            return tokens.ToArray();
        }
    }
}