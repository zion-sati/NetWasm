// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Spans whose length every caller agrees on, and spans that only look so. A method whose callers all pass one length
// reads a constant for it, so each case here passes a known length where the callee must still read the real one: a span
// reassigned, sliced or written through a reference between its creation and the call, a method also called through a
// delegate, an interface or a base class with another length, a recursion that passes a shorter span, and a callee that
// slices, reassigns or passes its parameter by reference. The spans come from each form C# has: a collection expression
// of one element, of several and of constants only, an array, a stackalloc, a UTF-8 literal, a default span and an empty
// one.
public sealed class SpanLengthArgumentCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void KnownSpanLengthsMatchDesktopAcrossCompilerProfilesAndTargets() =>
        runner.Run(new(
            "SpanLengthArgumentCorpus",
            "NetWasm.Correctness.SpanLengthArgumentCorpus",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.SpanLengthArgumentCorpus;

            public delegate int Measure(ReadOnlySpan<string> values);

            public interface IMeasure
            {
                int Read(ReadOnlySpan<string> values);
            }

            public sealed class Counting : IMeasure
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Read(ReadOnlySpan<string> values) => values.Length * 10 + values[^1].Length;
            }

            public sealed class Summing : IMeasure
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Read(ReadOnlySpan<string> values)
                {
                    var sum = 0;
                    foreach (var value in values) sum += value.Length;
                    return sum + (values.IsEmpty ? 1000 : values.Length);
                }
            }

            public abstract class Shape
            {
                public abstract int Read(ReadOnlySpan<int> values);
            }

            public sealed class First : Shape
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public override int Read(ReadOnlySpan<int> values) => values.IsEmpty ? -1 : values[0] * 3 + values.Length;
            }

            public sealed class Last : Shape
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public override int Read(ReadOnlySpan<int> values) => values.IsEmpty ? -2 : values[^1] * 5 + values.Length;
            }

            public sealed class Middle : Shape
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public override int Read(ReadOnlySpan<int> values) => values.IsEmpty ? -3 : values[^1] * 7 + values.Length;
            }

            public sealed class Doubled : Shape
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public override int Read(ReadOnlySpan<int> values) => values.IsEmpty ? -4 : values[^1] * 11 + values.Length;
            }

            public sealed class Tripled : Shape
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public override int Read(ReadOnlySpan<int> values) => values.IsEmpty ? -5 : values[^1] * 13 + values.Length;
            }

            public static class EntryPoint
            {
                private static int _hash;

                private static void Mix(int value) => _hash = unchecked((_hash ^ value) * 16777619);

                // Every caller passes one length.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int One(ReadOnlySpan<string> values) => values.Length == 1 ? values[0].Length : -values.Length;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Three(ReadOnlySpan<string> values)
                {
                    var sum = 0;
                    foreach (var value in values) sum = sum * 31 + value.Length;
                    return sum + values.Length;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FromArray(ReadOnlySpan<string> values) => values.Length == 2 ? values[1].Length : -1;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FromStack(Span<int> values)
                {
                    for (var index = 0; index < values.Length; index++) values[index] += index;
                    return values[^1] + values.Length;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Bytes(ReadOnlySpan<byte> values) => values.Length == 3 ? values[2] : -1;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Nothing(ReadOnlySpan<long> values) => values.IsEmpty ? 11 : values.Length;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int OutOfRange(ReadOnlySpan<int> values, int index)
                {
                    try
                    {
                        return values[index];
                    }
                    catch (IndexOutOfRangeException)
                    {
                        return -values.Length;
                    }
                }

                // Two callers, two lengths.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Either(ReadOnlySpan<string> values) => values.Length == 1 ? 100 : values.Length;

                // The span is changed between its creation and the call.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Reassigned(ReadOnlySpan<string> values) => values.IsEmpty ? 7 : values.Length;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Shortened(ReadOnlySpan<string> values) => values.IsEmpty ? 8 : values.Length;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Rewritten(Span<int> values) => values.Length * 100 + values[0];

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Shorten(ref ReadOnlySpan<string> values, int count) => values = values.Slice(count);

                // Called directly with one length and through a delegate with others.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Delegated(ReadOnlySpan<string> values) => values.Length == 1 ? 1 : values.Length * 7;

                // Recursions: a shorter span each time, the same parameter passed on, and another length passed on.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Shorter(ReadOnlySpan<int> values) => values.IsEmpty ? 0 : values[0] + 2 * Shorter(values.Slice(1));

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Same(ReadOnlySpan<int> values, int depth) => depth == 0 ? values.Length : values[depth % values.Length] + Same(values, depth - 1);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Other(ReadOnlySpan<int> values, int depth) => depth == 0 ? values.Length : values.Length * 10 + Other([depth, depth, depth, depth], depth - 1);

                // The callee changes its parameter.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Slices(ReadOnlySpan<int> values)
                {
                    var sum = values.Length;
                    while (!values.IsEmpty)
                    {
                        sum = sum * 3 + values[0] + values.Length;
                        values = values.Slice(1);
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Clears(ReadOnlySpan<int> values, bool clear)
                {
                    var before = values.Length;
                    if (clear) values = default;
                    return before * 10 + values.Length;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static ReadOnlySpan<int> Tail(ReadOnlySpan<int> values, int count) => values.Slice(count);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Replaces(ReadOnlySpan<int> values, int count)
                {
                    var before = values.Length;
                    values = Tail(values, count);
                    return values.IsEmpty ? before : before * 10 + values.Length;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ByReference(ReadOnlySpan<string> values, int count)
                {
                    var before = values.Length;
                    Shorten(ref values, count);
                    return before * 10 + values.Length;
                }

                private static bool Chosen(int input) => (input & 1) != 0;

                public static int Run(int input)
                {
                    _hash = unchecked((int)2166136261);
                    var text = Chosen(input) ? "odd" : "even!";

                    Mix(One([text]));
                    Mix(Three([text, "b", "cd"]));
                    Mix(FromArray(new string[] { text, "xyz" }));
                    Mix(FromStack(stackalloc int[4]));
                    Mix(Bytes("abc"u8));
                    Mix(Nothing(default));
                    Mix(Nothing([]));
                    Mix(OutOfRange([1, 2, 3], input));
                    Mix(OutOfRange([4, 5, 6], input + 2));

                    Mix(Either([text]));
                    Mix(Either([text, text]));

                    ReadOnlySpan<string> reassigned = [text];
                    if (Chosen(input)) reassigned = [text, text, text];
                    Mix(Reassigned(reassigned));

                    ReadOnlySpan<string> shortened = [text, "b", "c"];
                    Shorten(ref shortened, input & 3);
                    Mix(Shortened(shortened));

                    Span<int> rewritten = [1, 2, 3];
                    rewritten[0] = input;
                    Mix(Rewritten(rewritten));

                    Measure measure = Delegated;
                    Mix(Delegated([text]));
                    Mix(measure([text, "b"]));
                    Mix(measure([]));

                    IMeasure counting = Chosen(input) ? new Counting() : new Summing();
                    Mix(new Counting().Read([text]));
                    Mix(new Summing().Read([text]));
                    Mix(counting.Read([text, "bc"]));

                    // More overrides than the compiler tests for by type before it calls through the class.
                    Shape[] shapes = [new First(), new Last(), new Middle(), new Doubled(), new Tripled()];
                    var shape = shapes[input % shapes.Length];
                    Mix(new First().Read([1]));
                    Mix(new Last().Read([1]));
                    Mix(new Middle().Read([1]));
                    Mix(new Doubled().Read([1]));
                    Mix(new Tripled().Read([1]));
                    Mix(shape.Read([input, 2, 3]));
                    Mix(shape.Read(default));

                    Mix(Shorter([1, 2, input]));
                    Mix(Same([3, 4], input));
                    Mix(Other([5], input));

                    Mix(Slices([input, 6, 7]));
                    Mix(Replaces([8, 9, 10], input));
                    Mix(Clears([8, 9], Chosen(input)));
                    Mix(ByReference([text, "b"], input % 3));
                    return _hash;
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 3])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}
