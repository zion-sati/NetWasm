// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// new T[a, b] in a tree: arrays of several dimensions, whose types only the trees name.
public sealed class ExpressionRectangularCreationCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AnArrayOfSeveralDimensionsIsCreatedAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("RectangularCreation", Cases));

    private const string Cases = """
            public struct Cell { public int Value; public string Text; }
            private static string Shape(Array array)
            {
                var text = array.Rank + ":";
                for (var dimension = 0; dimension < array.Rank; dimension++) text += array.GetLength(dimension) + "x";
                return text + array.Length;
            }

            public static object OfNumbers()
            {
                Expression<Func<int, int[,]>> tree = n => new int[n, 3];
                var array = tree.Compile()(2);
                array[1, 2] = 7;
                return new object[] { Shape(array), array[1, 2] + array[0, 0], ((NewArrayExpression)tree.Body).Expressions.Count, tree.Body.NodeType, tree.Body.Type == typeof(int[,]) };
            }
            public static object OfThreeAndFourDimensions()
            {
                Expression<Func<int, long[,,]>> three = n => new long[n, n + 1, 2];
                Expression<Func<byte, double[,,,]>> four = n => new double[n, 1, n, 2];
                return new object[] { Shape(three.Compile()(3)), Shape(four.Compile()(2)) };
            }
            public static object OfReferencesAndStructs()
            {
                Expression<Func<int, string[,]>> text = n => new string[n, n];
                Expression<Func<long, Cell[,]>> cells = n => new Cell[2, n];
                Expression<Func<int, int?[,]>> maybe = n => new int?[n, 2];
                Expression<Func<int, int[,][]>> jagged = n => new int[n, 2][];
                var strings = text.Compile()(2);
                strings[1, 1] = "x";
                var made = cells.Compile()(3);
                made[1, 2].Text = "y";
                return new object[] { Shape(strings), strings[1, 1], Shape(made), made[1, 2].Text, made[0, 0].Text == null, Shape(maybe.Compile()(1)), Shape(jagged.Compile()(4)) };
            }
            public static object OfAGenericElement() => new object[] { Shape(Grid<char>(2, 5)), Shape(Grid<object>(1, 2)), Shape(Grid<DateTime>(0, 2)) };
            private static T[,] Grid<T>(int rows, int columns)
            {
                Expression<Func<T[,]>> tree = () => new T[rows, columns];
                return tree.Compile()();
            }
            public static object ANegativeLength()
            {
                Expression<Func<int, int[,]>> tree = n => new int[2, n];
                return tree.Compile()(-1);
            }
            public static object ALengthThatDoesNotFit()
            {
                Expression<Func<long, int[,]>> tree = n => new int[2, n];
                return tree.Compile()(1L << 40);
            }
            public static object WithChosenBounds()
            {
                Expression<Func<bool, int, int[,]>> tree = (wide, n) => new int[wide ? n * 2 : n, wide ? 1 : 3];
                var run = tree.Compile();
                return new object[] { Shape(run(true, 2)), Shape(run(false, 2)) };
            }
            private sealed class Doubler : ExpressionVisitor
            {
                protected override Expression VisitConstant(ConstantExpression node) => node.Value is int value ? Expression.Constant(value * 2) : node;
            }
            // A visitor's new bounds keep the array's type.
            public static object Rewritten()
            {
                Expression<Func<short[,]>> tree = () => new short[2, 3];
                var doubled = (Expression<Func<short[,]>>)new Doubler().Visit(tree);
                return new object[] { Shape(doubled.Compile()()), doubled.ToString().EndsWith("(4, 6)"), Shape(tree.Compile()()) };
            }
            // There is no array of void; a tree written by hand can still ask for one.
            public static object OfVoid() => Expression.NewArrayBounds(typeof(void), Expression.Constant(2), Expression.Constant(3)).NodeType;
        """;
}
