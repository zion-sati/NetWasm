// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// && and || of types with their own true and false operators, which decide whether the right operand runs.
public sealed class ExpressionConditionalLogicCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void TheTypesOperatorsDecideAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("ConditionalLogic", Cases));

    private const string Cases = """
            public struct Tri
            {
                public int Value;
                public string Text;
                public Tri(int value) { Value = value; Text = value.ToString(); }
                public static bool operator true(Tri tri) { Trace("t" + tri.Text); return tri.Value > 0; }
                public static bool operator false(Tri tri) { Trace("f" + tri.Text); return tri.Value < 0; }
                public static bool operator true(Tri? tri) => throw new InvalidOperationException();
                public static bool operator false(Tri? tri) => throw new InvalidOperationException();
                public static Tri operator &(Tri left, Tri right) { Trace("&"); return new Tri(Math.Min(left.Value, right.Value)); }
                public static Tri operator |(Tri left, Tri right) { Trace("|"); return new Tri(Math.Max(left.Value, right.Value)); }
            }
            public sealed class Filter<T>
            {
                public string Text = typeof(T) == typeof(int) ? "int" : "other";
                public static bool operator true(Filter<T> filter) => false;
                public static bool operator false(Filter<T> filter) => filter.Text == "none";
                public static Filter<T> operator &(Filter<T> left, Filter<T> right) => new Filter<T> { Text = left.Text + "&" + right.Text };
                public static Filter<T> operator |(Filter<T> left, Filter<T> right) => new Filter<T> { Text = left.Text + "|" + right.Text };
            }
            public class Query
            {
                public string Text;
                public static bool operator true(Query query) => false;
                public static bool operator false(Query query) => false;
                public static Query operator &(Query left, Query right) => new Query { Text = "(" + left.Text + " and " + right.Text + ")" };
                public static Query operator |(Query left, Query right) => new Query { Text = "(" + left.Text + " or " + right.Text + ")" };
            }
            public sealed class Named : Query { }

            private static string s_trace = "";
            private static void Trace(string step) => s_trace += step + " ";
            public static Tri Make(int value) { Trace("m" + value); return new Tri(value); }
            private static string Ran(Expression<Func<int, int, Tri>> tree, int left, int right)
            {
                s_trace = "";
                var result = tree.Compile()(left, right);
                return s_trace + "= " + result.Text;
            }

            public static object And() => new object[]
            {
                Ran((a, b) => Make(a) && Make(b), 1, 2), Ran((a, b) => Make(a) && Make(b), -1, 2), Ran((a, b) => Make(a) && Make(b), 0, -3),
            };
            public static object Or() => new object[]
            {
                Ran((a, b) => Make(a) || Make(b), 1, 2), Ran((a, b) => Make(a) || Make(b), -1, 2), Ran((a, b) => Make(a) || Make(b), 0, -3),
            };
            public static object Mixed() => new object[]
            {
                Ran((a, b) => Make(a) && Make(b) || Make(a + b), 0, 2), Ran((a, b) => (Make(a) || Make(b)) && Make(a - b), -1, 0),
            };
            public static object AsATest()
            {
                Expression<Func<int, int, string>> tree = (a, b) => Make(a) && Make(b) ? "yes" : "no";
                var run = tree.Compile();
                return new object[] { run(1, 1), run(1, 0), run(-1, 1) };
            }
            public static object OfAGenericType()
            {
                Expression<Func<Filter<int>, Filter<int>, Filter<int>>> and = (a, b) => a && b;
                Expression<Func<Filter<string>, Filter<string>, Filter<string>>> or = (a, b) => a || b;
                var none = new Filter<int> { Text = "none" };
                return new object[]
                {
                    and.Compile()(new Filter<int>(), new Filter<int>()).Text, ReferenceEquals(and.Compile()(none, new Filter<int>()), none),
                    or.Compile()(new Filter<string>(), new Filter<string>()).Text,
                };
            }
            public static object OfABaseType()
            {
                Expression<Func<Named, Query, Query>> tree = (a, b) => a && b || a;
                return new object[] { tree.Compile()(new Named { Text = "x" }, new Query { Text = "y" }).Text, tree.Body.NodeType, tree.ToString() };
            }
            // The operators are the type's, so a visitor can build the node again, and a tree can lift it.
            public static object BuiltAgain()
            {
                Expression<Func<int, int, Tri>> tree = (a, b) => Make(a) && Make(b);
                var node = (BinaryExpression)tree.Body;
                var again = Expression.MakeBinary(ExpressionType.AndAlso, node.Right, node.Left, false, node.Method);
                s_trace = "";
                var result = Expression.Lambda<Func<int, int, Tri>>(again, tree.Parameters).Compile()(1, -2);
                return new object[] { s_trace, result.Text, node.Method.Name };
            }
            public static object Lifted()
            {
                Expression<Func<int, int, Tri>> or = (a, b) => Make(a) || Make(b);
                var left = Expression.Parameter(typeof(Tri?), "left");
                var right = Expression.Parameter(typeof(Tri?), "right");
                var run = Expression.Lambda<Func<Tri?, Tri?, Tri?>>(Expression.OrElse(left, right, ((BinaryExpression)or.Body).Method), left, right).Compile();
                Tri? yes = new Tri(1), no = new Tri(-1);
                return new object[] { run(yes, null)?.Text, run(no, null)?.Text, run(null, yes)?.Text, run(no, yes)?.Text, run(no, no)?.Text };
            }
        """;
}
