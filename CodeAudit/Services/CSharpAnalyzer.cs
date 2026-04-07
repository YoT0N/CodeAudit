using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodeAudit.Models;

namespace CodeAudit.Services
{
    public static class CSharpAnalyzer
    {
        private static readonly Regex Comment1 = new(@"//.*$", RegexOptions.Multiline);
        private static readonly Regex Comment2 = new(@"/\*[\s\S]*?\*/");
        private static readonly Regex StringLit = new(@"""[^""]*""");
        private static readonly Regex Keywords = new(@"\b(if|else|for|foreach|while|do|switch|case|return|break|continue|throw|try|catch|finally|new|this|base|null|true|false|void|int|float|double|string|bool|var|class|struct|enum|interface|public|private|protected|static|readonly|const|using|namespace|typeof|sizeof|is|as|in|out|ref|params|yield|async|await)\b");
        private static readonly Regex SymOp = new(@"(\+\+|--|==|!=|<=|>=|<<|>>|&&|\|\||\+=|-=|\*=|/=|%=|->|=>|[-+*/=<>!%^&|~,()\[\]{};:\.])");
        private static readonly Regex Identifier = new(@"\b[a-zA-Z_][a-zA-Z0-9_]*\b");
        private static readonly Regex NumberLit = new(@"\b\d+(\.\d+)?[fFdDlLuU]?\b");
        private static readonly Regex PredRegex = new(@"\b(if|else if|for|foreach|while|do|switch|case)\b");

        public static HalsteadResult AnalyzeHalstead(string code)
        {
            var result = new HalsteadResult();
            var opDict = new Dictionary<string, int>();
            var operandDict = new Dictionary<string, int>();

            var cleaned = Comment1.Replace(code, " ");
            cleaned = Comment2.Replace(cleaned, " ");
            cleaned = StringLit.Replace(cleaned, " ");

            foreach (Match m in Keywords.Matches(cleaned))
                opDict[m.Value] = opDict.GetValueOrDefault(m.Value, 0) + 1;

            foreach (Match m in SymOp.Matches(cleaned))
                if (!string.IsNullOrWhiteSpace(m.Value))
                    opDict[m.Value] = opDict.GetValueOrDefault(m.Value, 0) + 1;

            var kwSet = new HashSet<string> {
                "if","else","for","foreach","while","do","switch","case","return","break",
                "continue","throw","try","catch","finally","new","this","base","null","true","false",
                "void","int","float","double","string","bool","var","class","struct","enum",
                "interface","public","private","protected","static","readonly","const","using",
                "namespace","typeof","sizeof","is","as","in","out","ref","params","yield","async","await"
            };

            foreach (Match m in Identifier.Matches(cleaned))
                if (!kwSet.Contains(m.Value))
                    operandDict[m.Value] = operandDict.GetValueOrDefault(m.Value, 0) + 1;

            foreach (Match m in NumberLit.Matches(cleaned))
                operandDict[m.Value] = operandDict.GetValueOrDefault(m.Value, 0) + 1;

            result.Operators = opDict.OrderByDescending(kv => kv.Value)
                .Select(kv => new HalsteadToken { Token = kv.Key, Type = "Оператор", Count = kv.Value }).ToList();
            result.Operands = operandDict.OrderByDescending(kv => kv.Value)
                .Select(kv => new HalsteadToken { Token = kv.Key, Type = "Операнд", Count = kv.Value }).ToList();

            return result;
        }

        public static McCabeResult AnalyzeMcCabe(string code)
        {
            var result = new McCabeResult();
            var nodes = new List<CfgNode>();
            var cleaned = Comment1.Replace(code, "");
            cleaned = Comment2.Replace(cleaned, "");
            var lines = cleaned.Split('\n').Select(l => l.TrimEnd()).Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();

            int nodeId = 1;
            int prevId = -1;
            int predicateCount = 0;

            var startNode = new CfgNode { Id = nodeId++, Label = "START", IsPredicate = false };
            nodes.Add(startNode);
            prevId = startNode.Id;

            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed == "{" || trimmed == "}") continue;

                bool isPred = Regex.IsMatch(trimmed, @"^\s*(if|else if|for|foreach|while|do|switch)\b");
                bool isReturn = trimmed.StartsWith("return");

                var node = new CfgNode
                {
                    Id = nodeId++,
                    Label = trimmed.Length > 40 ? trimmed[..40] + "..." : trimmed,
                    IsPredicate = isPred
                };
                if (isPred) predicateCount++;

                nodes.Add(node);
                if (prevId > 0)
                    nodes.First(n => n.Id == prevId).Successors.Add(node.Id);

                prevId = isReturn ? -1 : node.Id;
            }

            var endNode = new CfgNode { Id = nodeId, Label = "END", IsPredicate = false };
            nodes.Add(endNode);
            if (prevId > 0)
                nodes.First(n => n.Id == prevId).Successors.Add(endNode.Id);

            double x = 300, y = 20;
            foreach (var node in nodes) { node.X = x; node.Y = y; y += 70; }

            result.Nodes = nodes.Count;
            result.Predicates = predicateCount;
            result.Graph = nodes;
            result.Edges = nodes.Sum(n => n.Successors.Count);

            return result;
        }

        public static List<ChepinVariable> ExtractVariables(string code)
        {
            var cleaned = Comment1.Replace(code, "");
            cleaned = Comment2.Replace(cleaned, "");

            var result = new List<ChepinVariable>();
            var paramSet = new HashSet<string>();

            // Extract method params
            var methodMatch = Regex.Match(cleaned, @"\w+\s+\w+\s*\(([^)]*)\)");
            if (methodMatch.Success)
            {
                foreach (var p in methodMatch.Groups[1].Value.Split(','))
                {
                    var parts = p.Trim().Split(' ');
                    if (parts.Length >= 2)
                        paramSet.Add(parts.Last().Trim());
                }
            }

            var assignedSet = new HashSet<string>();
            foreach (Match m in Regex.Matches(cleaned, @"\b([a-zA-Z_][a-zA-Z0-9_]*)\s*(?:\+=|-=|\*=|/=|=)(?!=)"))
                assignedSet.Add(m.Groups[1].Value);

            var kwSet = new HashSet<string> {
                "if","else","for","foreach","while","do","switch","case","return","break",
                "continue","throw","try","catch","finally","new","this","base","null","true","false",
                "void","int","float","double","string","bool","var","class","struct","enum","public",
                "private","protected","static","readonly","const"
            };

            var allIdents = new HashSet<string>();
            foreach (Match m in Identifier.Matches(cleaned))
                if (!kwSet.Contains(m.Value))
                    allIdents.Add(m.Value);

            foreach (var id in allIdents.OrderBy(i => i))
            {
                ChepinType type;
                string just;
                if (paramSet.Contains(id)) { type = ChepinType.P; just = "Параметр методу"; }
                else if (Regex.IsMatch(cleaned, $@"\b{Regex.Escape(id)}\s*(==|!=|<=|>=|<|>)\b")) { type = ChepinType.C; just = "Використовується у логічній умові"; }
                else if (assignedSet.Contains(id)) { type = ChepinType.M; just = "Внутрішня змінна, що модифікується"; }
                else { type = ChepinType.T; just = "Службова змінна"; }

                result.Add(new ChepinVariable { Name = id, Type = type, Justification = just });
            }

            return result;
        }
    }
}
