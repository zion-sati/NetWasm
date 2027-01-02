// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// The node families and conversions beside the ones C# lambdas use every day: runtime variables, debug information,
// conversions to void, bool and char conversions, and access to an array of more than one dimension.
public sealed class ExpressionNodeShapesCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void OtherNodesAndConversionsRunAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("Nodes", Cases));

    private const string Cases = """
            private static object To<T, U>(T value) => Tree.Run<U>(Expression.Convert(Tree.Const<T>(value), typeof(U)));
            private static object Checked<T, U>(T value) => Tree.Run<U>(Expression.ConvertChecked(Tree.Const<T>(value), typeof(U)));

            public static object RuntimeVariables()
            {
                var x = Tree.Var<int>();
                var y = Tree.Var<string>();
                var variables = Tree.Run<IRuntimeVariables>(Expression.Block([x, y],
                    Expression.Assign(x, Tree.Const(3)), Expression.Assign(y, Tree.Const("why")), Expression.RuntimeVariables(x, y)));
                var before = new object[] { variables.Count, variables[0], variables[1] };
                variables[0] = 8;
                return new object[] { before, variables[0] };
            }
            public static object RuntimeVariablesShare()
            {
                var x = Tree.Var<int>();
                var seen = Tree.Var<IRuntimeVariables>();
                return Tree.Run<int>(Expression.Block([x, seen],
                    Expression.Assign(seen, Expression.RuntimeVariables(x)),
                    Expression.Assign(x, Tree.Const(5)),
                    Expression.Call(Tree.Method(() => Bump(null)), seen), x));
            }
            public static int Bump(IRuntimeVariables variables) { var value = (int)variables[0]; variables[0] = value + 1; return value; }
            public static object RuntimeVariablesParameter()
            {
                var x = Expression.Parameter(typeof(int));
                return Expression.Lambda<Func<int, IRuntimeVariables>>(Expression.RuntimeVariables(x), x).Compile()(4)[0];
            }
            public static object RuntimeVariablesNone() => Tree.Run<IRuntimeVariables>(Expression.RuntimeVariables()).Count;
            public static object RuntimeVariablesOutOfRange()
            {
                var x = Expression.Parameter(typeof(int));
                return Expression.Lambda<Func<int, IRuntimeVariables>>(Expression.RuntimeVariables(x), x).Compile()(4)[1];
            }
            public static object RuntimeVariablesInNestedLambda()
            {
                var x = Expression.Parameter(typeof(int));
                var inner = Expression.Lambda<Func<IRuntimeVariables>>(Expression.RuntimeVariables(x));
                return Expression.Lambda<Func<int, Func<IRuntimeVariables>>>(inner, x).Compile()(6)()[0];
            }
            public static object DebugInfo()
            {
                var document = Expression.SymbolDocument("file.cs");
                return Tree.Run<int>(Expression.Block(Expression.DebugInfo(document, 1, 1, 1, 5), Tree.Const(5), Expression.ClearDebugInfo(document), Tree.Const(6)));
            }
            public static object ConvertToVoid()
            {
                Tree.Do(Expression.Convert(Tree.Step(3), typeof(void)));
                return 1;
            }

            public static object CharComparison()
            {
                Expression<Func<char, bool>> letter = c => c >= 'a' && c <= 'z' || c == '_';
                var run = letter.Compile();
                return new object[] { run('m'), run('M'), run('_') };
            }
            public static object CharConversions() => new object[]
            {
                To<char, int>('a'), To<int, char>(98), To<char, ushort>('z'), To<char, double>('a'), To<double, char>(99.9), To<char, byte>('\u0161'),
                To<char?, int?>('a'), To<char?, int?>(null), To<int?, char?>(100), To<char, long?>('a'), To<int, char>(-1), To<char, sbyte>('\u00ff'),
            };
            public static object CharChecked() => new object[] { Checked<int, char>(65535), Checked<char, byte>('a') };
            public static object CharCheckedNegative() => Checked<int, char>(-1);
            public static object CharCheckedLarge() => Checked<long, char>(65536);
            public static object CharCheckedToByte() => Checked<char, byte>('\u0161');
            public static object CharCheckedToSByte() => Checked<char, sbyte>('\u00ff');
            public static object CharCheckedNull() => Checked<char?, int>(null);
            public static object CharCheckedDouble() => Checked<double, char>(-1.0);
            public static object BoolToNumber() => new object[] { To<bool, int>(true), To<bool, double>(false), To<bool, byte>(true), To<bool?, int?>(null) };
            public static object BoolToLong() => To<bool, long>(true);
            public static object NumberToBool() => To<int, bool>(1);

            public static object RectangularAccess()
            {
                var array = new int[2, 2] { { 1, 2 }, { 3, 4 } };
                return Tree.Run<int>(Expression.ArrayAccess(Tree.Const(array), Tree.Const(1), Tree.Const(0)));
            }
        """;
}
