// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// Elements of rectangular arrays, which C# reads in a tree by calling the array type's Get.
public sealed class ExpressionRectangularArrayCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ElementsAreReadAsOnDesktop() => runner.Run(ExpressionShapesFixture.Create("RectangularArrays", Cases));

    private const string Cases = """
            public struct Spot
            {
                public int X;
                public Spot(int x) { X = x; }
                public int Move() => ++X;
            }
            public sealed class Box
            {
                public int[,] Grid = { { 1, 2 }, { 3, 4 } };
                public string[,,] Cube = { { { "a", "b" }, { "c", null } } };
                public Spot[,] Spots = { { new Spot(5), new Spot(6) } };
                public int?[,] Maybe = { { 7, null } };
                public DayOfWeek[,] Days = { { DayOfWeek.Friday } };
                public nint[,] Sizes = { { 9 } };
                public int[,] None;
                public int[][,] Nested = { new int[,] { { 8 } } };
                public int Row = 1;
            }
            private static R Ask<R>(Expression<Func<Box, R>> tree) => tree.Compile()(new Box());
            private static MethodInfo Read<R>(Expression<Func<Box, R>> tree) => ((MethodCallExpression)tree.Body).Method;

            public static object Elements() => new object[]
            {
                Ask(b => b.Grid[b.Row, 0]), Ask(b => b.Cube[0, b.Row, 0]), Ask(b => b.Cube[0, 1, 1]), Ask(b => b.Spots[0, 1].X), Ask(b => b.Spots[0, 1]).X,
                Ask(b => b.Maybe[0, 0]), Ask(b => b.Maybe[0, 1]), Ask(b => b.Days[0, 0] == DayOfWeek.Friday), Ask(b => b.Nested[0][0, 0] + b.Grid[1, 1]),
                Ask(b => b.Sizes[0, 0].ToString()), Ask(b => b.Grid[b.Grid[0, 0], b.Grid.GetLength(1) - 1]),
            };
            // A method of the element runs on the element, not on a copy.
            public static object ChangedElement()
            {
                var box = new Box();
                Expression<Func<Box, int>> tree = b => b.Spots[0, 1].Move() + b.Spots[0, 1].Move();
                return new object[] { tree.Compile()(box), box.Spots[0, 1].X, box.Spots[0, 0].X };
            }
            public static object BeyondTheArray() => Ask(b => b.Grid[b.Row + 1, 0]);
            public static object BeforeTheArray() => Ask(b => b.Grid[0, -b.Row]);
            public static object OfNoArray() => Ask(b => b.None[b.Row, 0]);
            // Each index has its own bounds: these would reach an element of the array if only their offset were checked.
            public static object BeyondTheSecondDimension() => Ask(b => b.Grid[0, b.Row + 1]);
            public static object BeforeTheSecondDimension() => Ask(b => b.Grid[b.Row, -1]);
            public static object FarBeyondTheArray() => Ask(b => b.Grid[int.MaxValue, int.MaxValue * b.Row]);
            // An array of a more derived element type than the tree names.
            public static object ACovariantArray()
            {
                Expression<Func<object[,], int, object>> tree = (grid, at) => grid[0, at];
                var read = tree.Compile();
                return new object[] { read(new string[,] { { "a", null } }, 0), read(new string[,] { { "a", null } }, 1), read(new Box[1, 1], 0) };
            }
            private static Action<T, V> Store<T, V>(params int[] at)
            {
                var array = Expression.Parameter(typeof(T), "array");
                var value = Expression.Parameter(typeof(V), "value");
                var element = Expression.ArrayAccess(array, Array.ConvertAll(at, index => (Expression)Expression.Constant(index)));
                return Expression.Lambda<Action<T, V>>(Expression.Assign(element, value), array, value).Compile();
            }
            public static object Stores()
            {
                var grid = new int[2, 3];
                var texts = new string[1, 2];
                Store<int[,], int>(1, 2)(grid, 9);
                Store<object[,], object>(0, 1)(texts, "x");
                Store<object[,], object>(0, 0)(texts, "y");
                Store<object[,], object>(0, 0)(texts, null);
                return new object[] { grid[1, 2], grid[0, 2], texts[0, 0] == null, texts[0, 1] };
            }
            public static object AStoreBeyondTheSecondDimension()
            {
                var grid = new int[2, 3];
                try { Store<int[,], int>(0, 3)(grid, 9); return "stored"; }
                catch (IndexOutOfRangeException) { return grid[1, 0]; }
            }
            // The array keeps its element: a store of another type throws, and what it throws is the interpreter's to say.
            public static object AStoreOfAnotherType()
            {
                var texts = new string[1, 1] { { "kept" } };
                try { Store<object[,], object>(0, 0)(texts, 7); return "stored"; }
                catch (Exception exception) when (exception is ArrayTypeMismatchException or InvalidCastException) { return texts[0, 0]; }
            }
            // A text names types only where the host has the program's names, which the corpus runs don't.
            public static object TheMethod()
            {
                var get = Read(b => b.Grid[b.Row, 0]);
                var parameter = get.GetParameters()[1];
                return new object[]
                {
                    get.Name, get.ToString().Contains(" Get("), get.IsStatic, get.IsPublic, get.IsVirtual, get.DeclaringType == typeof(int[,]), get.ReturnType == typeof(int),
                    get.GetParameters().Length, parameter.Name, parameter.Position, parameter.ParameterType == typeof(int), parameter.Member == get,
                    get == Read(b => b.Grid[0, 0]), get == Read(b => b.Maybe[0, 0]), get.GetBaseDefinition() == get,
                    ((Expression<Func<Box, int>>)(b => b.Grid[b.Row, 0])).Body.ToString(),
                };
            }
            public static object ByHand()
            {
                var line = Expression.ArrayIndex(Expression.Constant(new[] { 7, 8 }), new Expression[] { Expression.Constant(1) });
                return new object[] { line.ToString().EndsWith("[1]"), Expression.Lambda<Func<int>>(line).Compile()() };
            }
        """;
}
