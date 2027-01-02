// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// A struct that no member in the program's trees changes, so the interpreter leaves out the copies only such a member
// needs. The copy that boxing makes must stay: code outside the tree can change the box through an interface. One more
// case whose tree changes a struct would bring all the copies back, so this program has its own test.
public sealed class ExpressionBoxedStructCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ABoxChangedOutsideTheTreeLeavesTheVariableAsOnDesktop() =>
        runner.Run(ExpressionShapesFixture.Create("BoxedStructs", Cases));

    private const string Cases = """
            public interface ITurn { void Turn(); }
            public struct Wheel : ITurn { public int Turns; public void Turn() => Turns++; }
            public static int Turn(object wheel) { ((ITurn)wheel).Turn(); return 0; }
            private static readonly MethodInfo TurnMethod = Tree.Method(() => Turn(null));
            // Boxed, changed outside and unboxed again, while the variable keeps its value.
            public static object VariableBoxedAndChangedOutside()
            {
                var (wheel, box) = (Tree.Var<Wheel>(), Tree.Var<object>());
                var turn = Expression.Call(TurnMethod, box);
                var pair = Tree.Run<Wheel[]>(Expression.Block([wheel, box],
                    Expression.Assign(box, Expression.Convert(wheel, typeof(object))),
                    turn,
                    Expression.Assign(wheel, Expression.Convert(box, typeof(Wheel))),
                    turn,
                    Expression.NewArrayInit(typeof(Wheel), wheel, Expression.Unbox(box, typeof(Wheel)))));
                return new object[] { pair[0].Turns, pair[1].Turns };
            }
        """;
}
