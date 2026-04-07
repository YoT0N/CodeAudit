using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodeAudit.Models;

namespace CodeAudit.Services
{
    public static class PythonAnalyzer
    {
        // Python operators
        private static readonly HashSet<string> PyOperators = new()
        {
            "def", "return", "if", "elif", "else", "for", "while", "in", "not", "and", "or",
            "import", "from", "class", "try", "except", "finally", "with", "as", "pass",
            "break", "continue", "raise", "yield", "lambda", "del", "global", "nonlocal",
            "assert", "is", "None", "True", "False",
            "=", "==", "!=", "<", ">", "<=", ">=",
            "+", "-", "*", "/", "//", "%", "**",
            "+=", "-=", "*=", "/=", "//=", "%=",
            "&", "|", "^", "~", "<<", ">>",
            "(", ")", "[", "]", "{", "}",
            ",", ":", ".", ";"
        };

        // Regex token patterns
        private static readonly Regex StringLiteral = new(@"(""""""[\s\S]*?""""""|'''[\s\S]*?'''|""[^""]*""|'[^']*')", RegexOptions.Multiline);
        private static readonly Regex Comment = new(@"#.*$", RegexOptions.Multiline);
        private static readonly Regex NumberLiteral = new(@"\b\d+(\.\d+)?\b");
        private static readonly Regex Identifier = new(@"\b[a-zA-Z_][a-zA-Z0-9_]*\b");
        private static readonly Regex Operator = new(@"(\*\*|//|==|!=|<=|>=|<<|>>|\+=|-=|\*=|/=|%=|//=|[-+*/=<>!%^&|~,()\[\]{};:\.])");
        private static readonly Regex Keywords = new(@"\b(def|return|if|elif|else|for|while|in|not|and|or|import|from|class|try|except|finally|with|as|pass|break|continue|raise|yield|lambda|del|global|nonlocal|assert|is|None|True|False)\b");
        private static readonly Regex Predicates = new(@"\b(if|elif|while|for)\b");

        public static HalsteadResult AnalyzeHalstead(string code)
        {
            var result = new HalsteadResult();
            var opDict = new Dictionary<string, int>();
            var operandDict = new Dictionary<string, int>();

            // Remove comments & strings to avoid false tokens
            var cleaned = Comment.Replace(code, " ");
            // Replace string literals with placeholder
            var strMatches = StringLiteral.Matches(cleaned).Cast<Match>().OrderByDescending(m => m.Index).ToList();
            foreach (var m in strMatches)
                cleaned = cleaned.Remove(m.Index, m.Length).Insert(m.Index, new string(' ', m.Length));

            // Extract keywords (operators)
            foreach (Match m in Keywords.Matches(cleaned))
            {
                var tok = m.Value;
                opDict[tok] = opDict.GetValueOrDefault(tok, 0) + 1;
            }

            // Extract symbolic operators
            foreach (Match m in Operator.Matches(cleaned))
            {
                var tok = m.Value;
                if (!string.IsNullOrWhiteSpace(tok))
                    opDict[tok] = opDict.GetValueOrDefault(tok, 0) + 1;
            }

            // Extract identifiers (operands) - skip keywords
            var kwSet = new HashSet<string> {
                "def","return","if","elif","else","for","while","in","not","and","or",
                "import","from","class","try","except","finally","with","as","pass",
                "break","continue","raise","yield","lambda","del","global","nonlocal",
                "assert","is","None","True","False"
            };
            foreach (Match m in Identifier.Matches(cleaned))
            {
                if (!kwSet.Contains(m.Value))
                    operandDict[m.Value] = operandDict.GetValueOrDefault(m.Value, 0) + 1;
            }

            // Extract numeric literals
            foreach (Match m in NumberLiteral.Matches(cleaned))
                operandDict[m.Value] = operandDict.GetValueOrDefault(m.Value, 0) + 1;

            result.Operators = opDict
                .OrderByDescending(kv => kv.Value)
                .Select(kv => new HalsteadToken { Token = kv.Key, Type = "Оператор", Count = kv.Value })
                .ToList();

            result.Operands = operandDict
                .OrderByDescending(kv => kv.Value)
                .Select(kv => new HalsteadToken { Token = kv.Key, Type = "Операнд", Count = kv.Value })
                .ToList();

            return result;
        }

        public static McCabeResult AnalyzeMcCabe(string code)
        {
            var result = new McCabeResult();
            var nodes = new List<CfgNode>();

            // Remove comments
            var cleaned = Comment.Replace(code, "");

            // Split into lines, filter blank
            var lines = cleaned.Split('\n')
                .Select(l => l.TrimEnd())
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToArray();

            int nodeId = 1;
            int prevId = -1;
            var predicateStack = new Stack<int>(); // for tracking nesting

            // Start node
            var startNode = new CfgNode { Id = nodeId++, Label = "START", IsPredicate = false };
            nodes.Add(startNode);
            prevId = startNode.Id;

            int predicateCount = 0;

            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                bool isPred = Regex.IsMatch(trimmed, @"^\s*(if|elif|else|for|while)\b");
                bool isElse = Regex.IsMatch(trimmed, @"^\s*else\s*:");
                bool isReturn = trimmed.StartsWith("return");

                var node = new CfgNode
                {
                    Id = nodeId++,
                    Label = trimmed.Length > 40 ? trimmed[..40] + "..." : trimmed,
                    IsPredicate = isPred && !isElse
                };

                if (isPred && !isElse) predicateCount++;

                nodes.Add(node);

                if (prevId > 0)
                    nodes.First(n => n.Id == prevId).Successors.Add(node.Id);

                prevId = isReturn ? -1 : node.Id;
            }

            // End node
            var endNode = new CfgNode { Id = nodeId, Label = "END", IsPredicate = false };
            nodes.Add(endNode);
            if (prevId > 0)
                nodes.First(n => n.Id == prevId).Successors.Add(endNode.Id);

            // Layout nodes in a vertical flow
            LayoutNodes(nodes);

            result.Nodes = nodes.Count;
            result.Predicates = predicateCount;
            result.Graph = nodes;

            int edgeCount = nodes.Sum(n => n.Successors.Count);
            result.Edges = edgeCount;

            return result;
        }

        private static void LayoutNodes(List<CfgNode> nodes)
        {
            double x = 300, y = 20;
            double yStep = 70;
            foreach (var node in nodes)
            {
                node.X = x;
                node.Y = y;
                y += yStep;
            }
        }

        public static List<ChepinVariable> ExtractVariables(string code)
        {
            var result = new List<ChepinVariable>();
            var cleaned = Comment.Replace(code, "");

            // Find function parameters
            var funcMatch = Regex.Match(cleaned, @"def\s+\w+\s*\(([^)]*)\)");
            var paramSet = new HashSet<string>();
            if (funcMatch.Success)
            {
                var paramStr = funcMatch.Groups[1].Value;
                foreach (var p in paramStr.Split(','))
                {
                    var pName = p.Trim().Split(':')[0].Split('=')[0].Trim();
                    if (!string.IsNullOrEmpty(pName) && pName != "self")
                        paramSet.Add(pName);
                }
            }

            // Find all assignments (left side = modified/internal)
            var assignedSet = new HashSet<string>();
            foreach (Match m in Regex.Matches(cleaned, @"\b([a-zA-Z_][a-zA-Z0-9_]*)\s*(?:\+=|-=|\*=|/=|=)(?!=)"))
                assignedSet.Add(m.Groups[1].Value);

            // Find all identifiers
            var allIdents = new HashSet<string>();
            foreach (Match m in Identifier.Matches(cleaned))
            {
                var id = m.Value;
                if (!IsKeyword(id)) allIdents.Add(id);
            }

            // Classify
            foreach (var id in allIdents.OrderBy(i => i))
            {
                ChepinType type;
                string just;

                if (paramSet.Contains(id))
                {
                    type = ChepinType.P;
                    just = "Вхідний параметр функції";
                }
                else if (Regex.IsMatch(cleaned, $@"\b{Regex.Escape(id)}\s*(==|!=|<=|>=|<|>)\b"))
                {
                    type = ChepinType.C;
                    just = "Використовується у предикатному виразі (управляє розгалуженням)";
                }
                else if (assignedSet.Contains(id) && !paramSet.Contains(id))
                {
                    type = ChepinType.M;
                    just = "Змінна, яка ініціалізується або модифікується всередині функції";
                }
                else
                {
                    type = ChepinType.T;
                    just = "Службова/проміжна змінна, не впливає на результат";
                }

                result.Add(new ChepinVariable { Name = id, Type = type, Justification = just });
            }

            return result;
        }

        private static readonly HashSet<string> KwSet = new()
        {
            "def","return","if","elif","else","for","while","in","not","and","or",
            "import","from","class","try","except","finally","with","as","pass",
            "break","continue","raise","yield","lambda","del","global","nonlocal",
            "assert","is","None","True","False","print","range","len","str","int","float",
            "list","dict","set","tuple","bool","type","self","cls"
        };
        private static bool IsKeyword(string s) => KwSet.Contains(s);
    }
}
