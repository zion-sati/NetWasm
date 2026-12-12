// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A new delegate passed to a method that invokes it reaches a copy of the method that calls the delegate's method
// directly, at the speed presets and Oz. Every way C# makes a delegate it does not cache: an explicit new of a static
// method, a lambda that captures a local, one that captures this, an extension method closed over its receiver, a
// lambda in a generic method, a variant conversion, instance methods of structs (one that writes its this, called again
// through the same delegate, a readonly struct's, a generic struct's, one returning its reference field, one that
// throws), a virtual method, a combined delegate, and a method that throws through Array.Sort and List.Sort. Then the
// delegates C# caches in a static field: a lambda that captures nothing and a method group, in a nested class and in a
// generic one, one field filled the same way in two places, and the fields a program fills with ??= that it also
// replaces, combines, passes by reference or reaches through an UnsafeAccessor from another class, whose value is not
// the delegate the ??= makes. At every preset against desktop.
public sealed class KnownDelegateCopyCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void DelegateCopiesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "KnownDelegateCopyCompatibilityCorpus" + optimization,
            "NetWasm.Correctness.KnownDelegateCopies",
            """
            using System;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.KnownDelegateCopies;

            public static class Text
            {
                public static int Shift(this string text, int value) => text.Length * 100 + value;
            }

            public abstract class Shape
            {
                public abstract int Area();
            }

            public sealed class Square(int side) : Shape
            {
                public override int Area() => side * side;
            }

            public struct Counter(int start)
            {
                public int Next() => ++start;
            }

            public readonly struct Scale(int factor)
            {
                public int Apply(int value) => value * factor;
            }

            public struct Holder<T>(T value)
            {
                public T Get() => value;
            }

            public struct Named(string name)
            {
                public object Greet() => name + "!" + name.Length;

                public int Check() => name.Length > 3 ? throw new InvalidOperationException("too long: " + name) : name.Length;
            }

            public static class Nested
            {
                public static int[] Sorted(int[] values)
                {
                    var copy = (int[])values.Clone();
                    Array.Sort(copy, static (left, right) => (left & 3).CompareTo(right & 3) * 4 + left.CompareTo(right));
                    return copy;
                }
            }

            public sealed class Box<T>
            {
                public T[] Sorted(T[] values, int mask)
                {
                    var copy = (T[])values.Clone();
                    Array.Sort(copy, static (left, right) => left!.GetHashCode().CompareTo(right!.GetHashCode()));
                    return copy;
                }
            }

            public sealed class Holder
            {
                private static Func<int, int>? _accessed;

                private static int Tripled(int value) => value * 3;

                private static int Apply(Func<int, int> function, int value) => function(value);

                public static int FromAccessed(int value) => Apply(_accessed ??= new Func<int, int>(Tripled), value);
            }

            public static class Intruder
            {
                [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "_accessed")]
                private static extern ref Func<int, int>? Accessed(Holder? owner);

                public static void Replace() => Accessed(null) = static value => value * 5;
            }

            public sealed class Sorter(int mask)
            {
                public int[] Sorted(int[] values)
                {
                    var copy = (int[])values.Clone();
                    Array.Sort(copy, (left, right) => (left ^ mask).CompareTo(right ^ mask));
                    return copy;
                }
            }

            public static class EntryPoint
            {
                private static int _hash;

                private static void Mix(int value) => _hash = unchecked((_hash ^ value) * 16777619);

                private static void Mix(int[] values)
                {
                    foreach (var value in values) Mix(value);
                }

                private static int Descending(int left, int right) => right.CompareTo(left);

                private static int Apply(Func<int, int> function, int value) => function(value);

                private static int Read(Func<int> read) => read is null ? -1 : read() + read();

                private static object Produce(Func<object> produce) => produce();

                private static T Larger<T>(T left, T right, Comparison<T> compare) => compare(left, right) >= 0 ? left : right;

                private static T Best<T>(T[] values, Func<T, int> score)
                {
                    var best = values[0];
                    foreach (var value in values)
                    {
                        if (score(value) > score(best)) best = value;
                    }
                    return best;
                }

                private static int Guarded(Func<int> read)
                {
                    try
                    {
                        return read();
                    }
                    catch (InvalidOperationException error)
                    {
                        return error.Message.Length;
                    }
                }

                private static int Fails() => throw new InvalidOperationException("no value");

                private static int Twice(Action action)
                {
                    var before = _hash;
                    action();
                    return _hash == before ? 0 : 1;
                }

                private static string Name() => "name";

                private static int Tripled(int value) => value * 3;

                private static int Doubled(int value) => value * 2;

                private static Func<int, int>? _shared;
                private static Func<int, int>? _replaced;
                private static Func<int, int>? _combined;
                private static Func<int, int>? _referenced;

                private static int FromShared(int value) => Apply(_shared ??= new Func<int, int>(Tripled), value);

                private static int AlsoFromShared(int value) => Apply(_shared ??= new Func<int, int>(Tripled), value + 1);

                private static int FromReplaced(int value) => Apply(_replaced ??= new Func<int, int>(Tripled), value);

                private static void Replace() => _replaced = new Func<int, int>(Doubled);

                private static int FromCombined(int value) => Apply(_combined ??= new Func<int, int>(Tripled), value);

                private static void Combine() => _combined += new Func<int, int>(Doubled);

                private static int FromReferenced(int value) => Apply(_referenced ??= new Func<int, int>(Tripled), value);

                private static void Assign(ref Func<int, int>? slot) => slot = new Func<int, int>(Doubled);

                public static int Run(int input)
                {
                    _hash = unchecked((int)2166136261);
                    int[] values = [5 + input, 3, 9, input, 7, 1, 8 - input, 2, 6, 4];

                    var explicitStatic = (int[])values.Clone();
                    Array.Sort(explicitStatic, new Comparison<int>(Descending));
                    Mix(explicitStatic);

                    var modulus = input + 3;
                    var captured = (int[])values.Clone();
                    Array.Sort(captured, (left, right) => (left % modulus).CompareTo(right % modulus) * 2 + left.CompareTo(right));
                    Mix(captured);

                    Mix(new Sorter(input + 1).Sorted(values));

                    var list = new List<int>(values);
                    list.Sort((left, right) => (right - modulus).CompareTo(left - modulus));
                    Mix(list.ToArray());

                    var text = new string('x', input + 2);
                    Mix(Apply(text.Shift, input));
                    Mix(Apply(value => value * modulus, input + 4));

                    Mix(Larger(input, 4, (left, right) => (left % modulus) - (right % modulus)));
                    Mix(Larger("ab" + input, "b", (left, right) => string.CompareOrdinal(left, right) * modulus).Length);
                    Mix(Best(values, value => -Math.Abs(value - modulus)));

                    Mix(((string)Produce(new Func<string>(Name))).Length);

                    var counter = new Counter(input);
                    Mix(Read(new Func<int>(counter.Next)));
                    Mix(counter.Next());
                    Func<int> next = counter.Next;
                    Mix(Read(next));
                    Mix(Read(next));
                    Mix(Apply(new Scale(input + 2).Apply, input + 1));
                    Mix(Read(new Holder<int>(input * 5).Get));
                    Mix(((string)Produce(new Holder<string>("held" + input).Get)).Length);
                    Mix(((string)Produce(new Named("ab" + input).Greet)).Length);
                    Mix(Guarded(new Named("a" + input).Check));
                    Mix(Guarded(new Named("abcd" + input).Check));

                    Shape shape = new Square(input + 2);
                    Mix(Read(shape.Area));

                    Mix(Guarded(new Func<int>(Fails)));
                    Mix(Guarded(() => input * 3));

                    Action combined = () => Mix(input + 11);
                    combined += () => Mix(input + 13);
                    Mix(Twice(combined));
                    Mix(Twice(new Action(() => Mix(modulus))));

                    var cachedLambda = (int[])values.Clone();
                    Array.Sort(cachedLambda, static (left, right) => right.CompareTo(left));
                    Mix(cachedLambda);
                    var methodGroup = (int[])values.Clone();
                    Array.Sort(methodGroup, Descending);
                    Mix(methodGroup);
                    var cachedList = new List<int>(values);
                    cachedList.Sort(static (left, right) => (left % 4).CompareTo(right % 4) * 16 + left.CompareTo(right));
                    Mix(cachedList.ToArray());
                    Mix(Nested.Sorted(values));
                    Mix(new Box<int>().Sorted(values, input).Length);
                    Mix(Apply(static value => value * 7, input));
                    Mix(Apply(Tripled, input + 1));

                    Mix(FromShared(input));
                    Mix(AlsoFromShared(input));
                    Mix(FromReplaced(input));
                    Replace();
                    Mix(FromReplaced(input));
                    Mix(FromCombined(input));
                    Combine();
                    Mix(FromCombined(input));
                    Mix(FromReferenced(input));
                    Assign(ref _referenced);
                    Mix(FromReferenced(input));
                    Mix(Holder.FromAccessed(input));
                    Intruder.Replace();
                    Mix(Holder.FromAccessed(input));

                    try
                    {
                        Array.Sort(values, static (left, right) => left == 3 ? throw new ArgumentException("cached") : left - right);
                        Mix(-8);
                    }
                    catch (InvalidOperationException error) when (error.InnerException is ArgumentException inner)
                    {
                        Mix(inner.Message.Length);
                    }

                    try
                    {
                        Array.Sort(values, new Comparison<int>((left, right) => left == input ? throw new ArgumentException("compare") : left - right));
                        Mix(-9);
                    }
                    catch (InvalidOperationException error) when (error.InnerException is ArgumentException inner)
                    {
                        Mix(inner.Message.Length);
                    }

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
