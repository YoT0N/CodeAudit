using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodeAudit.Models
{
    // ─────────────────────── Halstead ───────────────────────
    public class HalsteadToken
    {
        public string Token { get; set; } = "";
        public string Type { get; set; } = ""; // "Operator" | "Operand"
        public int Count { get; set; }
    }

    public class HalsteadResult
    {
        public List<HalsteadToken> Operators { get; set; } = new();
        public List<HalsteadToken> Operands { get; set; } = new();
        public int n1 => Operators.Count;
        public int n2 => Operands.Count;
        public int N1 => Operators.Sum(t => t.Count);
        public int N2 => Operands.Sum(t => t.Count);
        public int n => n1 + n2;
        public int N => N1 + N2;
        public double V => N > 0 && n > 1 ? N * Math.Log2(n) : 0;
        public double D => n2 > 0 ? (double)n1 / 2 * ((double)N2 / n2) : 0;
        public double E => V * D;
        public double T => E / 18.0;
        public double B => Math.Pow(E, 2.0 / 3.0) / 3000.0;
    }

    // ─────────────────────── McCabe ───────────────────────
    public class CfgNode
    {
        public int Id { get; set; }
        public string Label { get; set; } = "";
        public bool IsPredicate { get; set; }
        public List<int> Successors { get; set; } = new();
        public double X { get; set; }
        public double Y { get; set; }
    }

    public class McCabeResult
    {
        public int Nodes { get; set; }
        public int Edges { get; set; }
        public int Predicates { get; set; }
        public int VG => Predicates + 1;
        public List<CfgNode> Graph { get; set; } = new();
    }

    // ─────────────────────── Chepin ───────────────────────
    public enum ChepinType { P = 1, M = 2, C = 3, T = 4 }

    public class ChepinVariable
    {
        public string Name { get; set; } = "";
        public ChepinType Type { get; set; } = ChepinType.P;
        public string Justification { get; set; } = "";

        public double Weight => Type switch
        {
            ChepinType.P => 1.0,
            ChepinType.M => 2.0,
            ChepinType.C => 3.0,
            ChepinType.T => 0.5,
            _ => 1.0
        };
    }

    public class ChepinResult
    {
        public List<ChepinVariable> Variables { get; set; } = new();
        public double Q => Variables.Sum(v => v.Weight);
        public int CountP => Variables.Count(v => v.Type == ChepinType.P);
        public int CountM => Variables.Count(v => v.Type == ChepinType.M);
        public int CountC => Variables.Count(v => v.Type == ChepinType.C);
        public int CountT => Variables.Count(v => v.Type == ChepinType.T);
    }

    // ─────────────────────── Audit Result ───────────────────────
    public class AuditResult
    {
        public HalsteadResult Halstead { get; set; } = new();
        public McCabeResult McCabe { get; set; } = new();
        public ChepinResult Chepin { get; set; } = new();
        public string Language { get; set; } = "Python";

        public string Verdict
        {
            get
            {
                if (McCabe.VG <= 10 && Halstead.B < 0.5)
                    return "RELEASE_RECOMMENDED";
                else if (McCabe.VG > 20 || Halstead.B > 2.0)
                    return "CRITICAL";
                else
                    return "REFACTORING_REQUIRED";
            }
        }
    }
}
