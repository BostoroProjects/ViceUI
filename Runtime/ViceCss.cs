using System;
using System.Collections.Generic;
using System.Globalization;

namespace ViceEmporium.ViceUI
{
    // CSS lengths that follow the window or the parent, as the compiler stores them (Tools~/cssmath.mjs):
    // calc(), min(), max(), clamp(), + - * / and parentheses over px, %, vw, vh, vmin, vmax and plain numbers.
    // var(), em and rem are resolved at build time. Parsed expressions are cached by their text.
    public static class ViceCss
    {
        public struct Context
        {
            public float vw, vh, percent;
            public Context(float viewportWidth, float viewportHeight, float percentBase) { vw = viewportWidth; vh = viewportHeight; percent = percentBase; }
        }

        abstract class Node { public abstract float Eval(in Context c); }
        sealed class Value : Node
        {
            public float n; public string u;
            public override float Eval(in Context c) => u switch
            {
                "%" => n * c.percent / 100f,
                "vw" => n * c.vw / 100f,
                "vh" => n * c.vh / 100f,
                "vmin" => n * Math.Min(c.vw, c.vh) / 100f,
                "vmax" => n * Math.Max(c.vw, c.vh) / 100f,
                _ => n,
            };
        }
        sealed class Op : Node
        {
            public char op; public Node a, b;
            public override float Eval(in Context c)
            {
                float x = a.Eval(c), y = b.Eval(c);
                return op == '+' ? x + y : op == '-' ? x - y : op == '*' ? x * y : x / y;
            }
        }
        sealed class Fn : Node
        {
            public string f; public Node[] args;
            public override float Eval(in Context c)
            {
                if (f == "clamp") return Math.Max(args[0].Eval(c), Math.Min(args[1].Eval(c), args[2].Eval(c)));
                float r = args[0].Eval(c);
                for (int i = 1; i < args.Length; i++) r = f == "min" ? Math.Min(r, args[i].Eval(c)) : Math.Max(r, args[i].Eval(c));
                return r;
            }
        }

        static readonly Dictionary<string, Node> cache = new Dictionary<string, Node>();

        public static float Evaluate(string expression, in Context context)
        {
            if (!cache.TryGetValue(expression, out var node)) cache[expression] = node = Parse(expression);
            return node.Eval(context);
        }

        public static bool TryEvaluate(string expression, in Context context, out float value)
        {
            value = 0;
            if (string.IsNullOrEmpty(expression)) return false;
            value = Evaluate(expression, context);
            return true;
        }

        static Node Parse(string text)
        {
            int i = 0;
            void Skip() { while (i < text.Length && char.IsWhiteSpace(text[i])) i++; }
            char Peek() { Skip(); return i < text.Length ? text[i] : '\0'; }
            Node Sum()
            {
                var a = Product();
                // A sign between terms needs spaces in CSS: "a - b", never "a -b".
                while ((Peek() == '+' || Peek() == '-') && i + 1 < text.Length && char.IsWhiteSpace(text[i + 1]))
                {
                    char op = text[i++];
                    a = new Op { op = op, a = a, b = Product() };
                }
                return a;
            }
            Node Product()
            {
                var a = Unit();
                while (Peek() == '*' || Peek() == '/') { char op = text[i++]; a = new Op { op = op, a = a, b = Unit() }; }
                return a;
            }
            Node Unit()
            {
                char c = Peek();
                if (c == '(') { i++; var v = Sum(); Expect(')'); return v; }
                if (c == '-' && i + 1 < text.Length && !char.IsDigit(text[i + 1]) && text[i + 1] != '.')
                { i++; return new Op { op = '*', a = new Value { n = -1, u = "" }, b = Unit() }; }
                if (char.IsDigit(c) || c == '.' || c == '-' || c == '+')
                {
                    int start = i;
                    if (text[i] == '-' || text[i] == '+') i++;
                    while (i < text.Length && (char.IsDigit(text[i]) || text[i] == '.')) i++;
                    if (i < text.Length && (text[i] == 'e' || text[i] == 'E') && i + 1 < text.Length && (char.IsDigit(text[i + 1]) || text[i + 1] == '-' || text[i + 1] == '+'))
                    { i += 2; while (i < text.Length && char.IsDigit(text[i])) i++; }
                    float n = float.Parse(text.Substring(start, i - start), CultureInfo.InvariantCulture);
                    int u = i;
                    while (i < text.Length && (char.IsLetter(text[i]) || text[i] == '%')) i++;
                    var unit = text.Substring(u, i - u).ToLowerInvariant();
                    if (unit != "" && unit != "px" && unit != "%" && unit != "vw" && unit != "vh" && unit != "vmin" && unit != "vmax")
                        throw new FormatException("ViceCss: unit " + unit + " in " + text);
                    return new Value { n = n, u = unit };
                }
                if (char.IsLetter(c))
                {
                    int start = i;
                    while (i < text.Length && (char.IsLetter(text[i]) || text[i] == '-')) i++;
                    var f = text.Substring(start, i - start).ToLowerInvariant();
                    Expect('(');
                    var args = new List<Node> { Sum() };
                    while (Peek() == ',') { i++; args.Add(Sum()); }
                    Expect(')');
                    if (f == "calc" && args.Count == 1) return args[0];
                    if (f == "clamp" && args.Count == 3 || (f == "min" || f == "max") && args.Count > 0) return new Fn { f = f, args = args.ToArray() };
                    throw new FormatException("ViceCss: " + f + "() in " + text);
                }
                throw new FormatException("ViceCss: unexpected '" + c + "' in " + text);
            }
            void Expect(char c) { if (Peek() != c) throw new FormatException("ViceCss: expected '" + c + "' in " + text); i++; }
            var tree = Sum();
            if (Peek() != '\0') throw new FormatException("ViceCss: unexpected '" + Peek() + "' in " + text);
            return tree;
        }
    }
}
