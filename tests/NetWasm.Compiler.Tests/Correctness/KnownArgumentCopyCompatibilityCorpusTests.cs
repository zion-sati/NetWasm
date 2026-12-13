// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Calls that pass null or a new object to a method that tests the argument or calls through it reach a copy of the
// method with the value fixed at the speed presets and Oz. Every shape C# writes for a null test, calls through an
// object to an interface method, an override, an inherited method, a default interface method and a generic virtual
// method, a value passed on down a chain and around a recursion, a callee that replaces its argument, this as the known
// value, a null receiver that must still throw, and CoreLib callees, at every preset against desktop.
public sealed class KnownArgumentCopyCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void CopiesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "KnownArgumentCopyCompatibilityCorpus" + optimization,
            "NetWasm.Correctness.KnownArgumentCopies",
            """
            using System;

            namespace NetWasm.Correctness.KnownArgumentCopies;

            public interface IShape
            {
                int Area();
                int Doubled() => Area() * 2;
                T Convert<T>(Func<int, T> convert);
            }

            public abstract class Shape : IShape
            {
                public abstract int Area();
                public virtual int Sides => 0;
                public int Described() => Area() * 10 + Sides;
                public virtual T Convert<T>(Func<int, T> convert) => convert(Area());
            }

            public class Square(int side) : Shape
            {
                public override int Area() => side * side;
                public override int Sides => 4;
            }

            public sealed class Tile(int side) : Square(side)
            {
                public override T Convert<T>(Func<int, T> convert) => convert(-Area());
            }

            public sealed class Circle(int radius) : Shape
            {
                public override int Area() => 3 * radius * radius;
            }

            public sealed class Marker : IShape
            {
                int IShape.Area() => 7;
                public T Convert<T>(Func<int, T> convert) => convert(70);
            }

            public static class EntryPoint
            {
                private static int _hash;

                private static void Mix(int value) => _hash = unchecked((_hash ^ value) * 16777619);

                private static void Mix(string? text)
                {
                    if (text is null) { Mix(-1); return; }
                    Mix(text.Length);
                    foreach (var c in text) Mix(c);
                }

                private static int Equal(IShape? shape) => shape == null ? -1 : shape.Area();
                private static int NotEqual(IShape? shape) => shape != null ? shape.Area() : -2;
                private static int Pattern(IShape? shape) => shape is null ? -3 : shape is not null ? shape.Doubled() : 0;
                private static int Conditional(IShape? shape) => shape?.Area() ?? -4;
                private static int Coalesced(IShape? shape) => (shape ?? new Circle(1)).Area();
                private static bool Same(IShape? shape) => ReferenceEquals(shape, null);
                private static int Loop(IShape shape, int count)
                {
                    var total = 0;
                    for (var index = 0; index < count; index++) total += shape.Area() + index;
                    return total;
                }

                private static int Described(Shape shape) => shape.Described() + shape.Sides;
                private static string Converted(IShape shape) => shape.Convert(static area => "a" + area);
                private static int Chain(IShape? shape, int depth) => depth == 0 ? Equal(shape) : Chain(shape, depth - 1) + depth;
                private static int Outer(IShape? shape) => Middle(shape, 2);
                private static int Middle(IShape? shape, int scale) => Inner(shape) * scale;
                private static int Inner(IShape? shape) => shape is null ? 5 : shape.Area();

                // The argument is replaced before it is tested, so the value the caller passed is not what is tested.
                private static int Replaced(IShape? shape)
                {
                    shape ??= new Square(9);
                    return shape.Area();
                }

                private static int Throws(IShape? shape)
                {
                    try
                    {
                        return shape!.Area();
                    }
                    catch (NullReferenceException)
                    {
                        return -6;
                    }
                }

                private static int Guarded(IShape? shape)
                {
                    try
                    {
                        ArgumentNullException.ThrowIfNull(shape);
                        return shape.Area();
                    }
                    catch (ArgumentNullException error)
                    {
                        Mix(error.ParamName);
                        return -7;
                    }
                }

                private static int Delegated(Func<int>? read) => read is null ? -8 : read();

                public static int Run(int input)
                {
                    _hash = unchecked((int)2166136261);
                    Mix(Equal(null));
                    Mix(Equal(new Square(input)));
                    Mix(Equal(new Circle(input + 1)));
                    Mix(Equal(new Marker()));
                    Mix(NotEqual(null));
                    Mix(NotEqual(new Tile(input + 2)));
                    Mix(Pattern(null));
                    Mix(Pattern(new Square(input)));
                    Mix(Pattern(new Marker()));
                    Mix(Conditional(null));
                    Mix(Conditional(new Circle(input)));
                    Mix(Coalesced(null));
                    Mix(Coalesced(new Square(input + 3)));
                    Mix(Same(null) ? 1 : 0);
                    Mix(Same(new Marker()) ? 1 : 0);
                    Mix(Loop(new Square(input + 1), 3 + input));
                    Mix(Loop(new Tile(input), 2));
                    Mix(Loop(new Marker(), input));
                    Mix(Described(new Square(input)));
                    Mix(Described(new Tile(input + 1)));
                    Mix(Described(new Circle(input)));
                    Mix(Converted(new Square(input)));
                    Mix(Converted(new Tile(input)));
                    Mix(Converted(new Marker()));
                    Mix(Chain(null, input + 2));
                    Mix(Chain(new Circle(input), 3));
                    Mix(Outer(null));
                    Mix(Outer(new Tile(input + 4)));
                    Mix(Replaced(null));
                    Mix(Replaced(new Circle(input)));
                    Mix(Throws(null));
                    Mix(Throws(new Square(input)));
                    Mix(Guarded(null));
                    Mix(Guarded(new Marker()));
                    Mix(Delegated(null));
                    Mix(Delegated(() => input * 11));
                    Mix(new Tile(input + 1).Described());
                    Mix(new Circle(input).Described());
                    Mix(string.IsNullOrEmpty(null) ? 1 : 0);
                    Mix(string.Concat((string?)null, "x" + input));
                    Mix(string.Join(",", new string[] { "a", null!, "c" + input }));
                    return _hash;
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 5])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
        });
}
