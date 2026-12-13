// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over enumerators whose MoveNext tests the next index before storing it, as ReadOnlySpan<T>.Enumerator's does,
// which the optimizer counts as counted loops, against desktop .NET: a span wrapper's foreach, enumerators of scalar
// fields, one stepping by two, and one whose span is a public field; the same loop written out, with an int and a
// native int counter; the enumerator's index read after the loop; a copy of the enumerator taken mid-iteration, the
// enumerator passed by reference to a call that moves it, and its span field's address passed to a call that replaces
// it; a next index that wraps past int.MaxValue; a bound read from an object that turns null inside a protected block,
// with the index read after it and not; empty and default spans; and a span over a null reference with a nonzero
// length, whose first element's read throws NullReferenceException.
public sealed class EnumeratorLoopDifferentialTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization, string> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, string>();
        foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.None, FinalWasmOptimization.O1,
                     FinalWasmOptimization.O3, FinalWasmOptimization.Oz])
        {
            cases.Add(optimization, "Release-Wasm32-Direct-Linked");
            cases.Add(optimization, "Debug-Wasm32-Direct-Linked");
        }
        // Native ints and references are 64-bit there.
        cases.Add(FinalWasmOptimization.None, "Release-Wasm64-Direct-Linked");
        cases.Add(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked");
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EnumeratorLoopsMatchDesktop(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new CorpusFixture("EnumeratorLoops", "NetWasm.Correctness.EnumeratorLoops", Source, [0, 1, 2, 3])
        {
            CaseId = "loops.enumerator-loops",
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare loops over enumerators that test the next index before storing it with desktop .NET.",
            Optimization = optimization,
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.EnumeratorLoops;

        public ref struct SpanWrapper<T>
        {
            public ReadOnlySpan<T> Span;
            public ReadOnlySpan<T>.Enumerator GetEnumerator() => Span.GetEnumerator();
        }

        public ref struct Flat
        {
            private ref int _reference;
            private int _length;
            private int _index;

            public Flat(ReadOnlySpan<int> span)
            {
                _reference = ref MemoryMarshal.GetReference(span);
                _length = span.Length;
                _index = -1;
            }

            public Flat GetEnumerator() => this;

            public int Index => _index;

            public bool MoveNext()
            {
                int index = _index + 1;
                if (index < _length)
                {
                    _index = index;
                    return true;
                }
                return false;
            }

            public ref readonly int Current
            {
                get
                {
                    if ((uint)_index >= (uint)_length) throw new IndexOutOfRangeException();
                    return ref Unsafe.Add(ref _reference, (nint)(uint)_index);
                }
            }
        }

        public ref struct Pairs
        {
            private ReadOnlySpan<int> _span;
            private int _index;

            public Pairs(ReadOnlySpan<int> span)
            {
                _span = span;
                _index = -2;
            }

            public Pairs GetEnumerator() => this;

            public bool MoveNext()
            {
                int index = _index + 2;
                if (index < _span.Length)
                {
                    _index = index;
                    return true;
                }
                return false;
            }

            public int Current => _span[_index];
        }

        public ref struct Cursor
        {
            public ReadOnlySpan<int> Span;
            public int Index;

            public bool MoveNext()
            {
                int index = Index + 1;
                if (index < Span.Length)
                {
                    Index = index;
                    return true;
                }
                return false;
            }

            public int Current => Span[Index];
        }

        public sealed class Box
        {
            public int Length;
        }

        public static class EntryPoint
        {
            private static int _trace = 17;

            private static void Mark(int value) => _trace = unchecked(_trace * 31 + value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumWrapper(SpanWrapper<int> wrapper)
            {
                int sum = 0;
                foreach (int value in wrapper) sum = unchecked(sum * 3 + value);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumFlat(ReadOnlySpan<int> span)
            {
                int sum = 0;
                foreach (int value in new Flat(span)) sum = unchecked(sum * 5 + value);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FlatIndexAfter(ReadOnlySpan<int> span)
            {
                var flat = new Flat(span);
                int sum = 0;
                while (flat.MoveNext()) sum = unchecked(sum + flat.Current);
                return unchecked(sum * 1000 + flat.Index);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumPairs(ReadOnlySpan<int> span)
            {
                int sum = 0;
                foreach (int value in new Pairs(span)) sum = unchecked(sum * 7 + value);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumCursor(ReadOnlySpan<int> span)
            {
                var cursor = new Cursor { Span = span, Index = -1 };
                int sum = 0;
                while (cursor.MoveNext()) sum = unchecked(sum * 11 + cursor.Current);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Copied(SpanWrapper<int> wrapper, int at)
            {
                int sum = 0;
                var e = wrapper.GetEnumerator();
                while (e.MoveNext())
                {
                    sum = unchecked(sum + e.Current);
                    if (e.Current == at)
                    {
                        var copy = e;
                        while (copy.MoveNext()) sum = unchecked(sum * 3 + copy.Current);
                    }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Skip(ref ReadOnlySpan<int>.Enumerator e) => e.MoveNext();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Skipping(SpanWrapper<int> wrapper)
            {
                int sum = 0;
                var e = wrapper.GetEnumerator();
                while (e.MoveNext())
                {
                    sum = unchecked(sum * 3 + e.Current);
                    if ((e.Current & 3) == 0 && !Skip(ref e)) break;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Shrink(ref ReadOnlySpan<int> span) => span = span.Slice(0, span.Length / 2);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Shrinking(ReadOnlySpan<int> span)
            {
                var cursor = new Cursor { Span = span, Index = -1 };
                int sum = 0;
                while (cursor.MoveNext())
                {
                    sum = unchecked(sum * 3 + cursor.Current);
                    if (cursor.Index == 3) Shrink(ref cursor.Span);
                }
                return unchecked(sum * 100 + cursor.Index);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Written(ReadOnlySpan<int> span, int stop)
            {
                ref int first = ref MemoryMarshal.GetReference(span);
                int length = span.Length, index = -1, sum = 0;
                goto test;
            body:
                if (Unsafe.Add(ref first, index) == stop) goto done;
                sum = unchecked(sum + Unsafe.Add(ref first, index));
            test:
                int next = index + 1;
                if (next < length)
                {
                    index = next;
                    goto body;
                }
            done:
                return unchecked(sum * 1000 + index);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WrittenNative(ReadOnlySpan<int> span)
            {
                ref int first = ref MemoryMarshal.GetReference(span);
                nint length = span.Length, index = -1;
                int sum = 0;
                goto test;
            body:
                sum = unchecked(sum * 3 + Unsafe.Add(ref first, index));
            test:
                nint next = index + 1;
                if (next < length)
                {
                    index = next;
                    goto body;
                }
                return unchecked(sum * 1000 + (int)index);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Wrapping(int start, int bound)
            {
                int index = start, sum = 0, count = 0;
                goto test;
            body:
                sum = unchecked(sum * 3 + index);
                if (++count > 6) goto done;
            test:
                int next = unchecked(index + 3);
                if (next < bound)
                {
                    index = next;
                    goto body;
                }
            done:
                return unchecked(sum * 10 + count + index);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BoundThrows(Box? box, int at)
            {
                int index = -1, sum = 0;
                try
                {
                    goto test;
                body:
                    sum += index;
                    if (index == at) box = null;
                test:
                    int next = index + 1;
                    if (next < box!.Length)
                    {
                        index = next;
                        goto body;
                    }
                }
                catch (NullReferenceException)
                {
                    sum += 1000;
                }
                return sum * 100 + index;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BoundThrowsUnread(Box? box, int at)
            {
                int index = -1, sum = 0;
                try
                {
                    goto test;
                body:
                    sum += index * 3;
                    if (index == at) box = null;
                test:
                    int next = index + 1;
                    if (next < box!.Length)
                    {
                        index = next;
                        goto body;
                    }
                }
                catch (NullReferenceException)
                {
                    sum += 1000;
                }
                return sum;
            }

            public static int Trace() => _trace;

            public static int Run(int input)
            {
                _trace = 17;
                var values = new int[37 + input * 5];
                for (var i = 0; i < values.Length; i++) values[i] = unchecked(i * 2654435 ^ (i >> 1)) - input;
                ReadOnlySpan<int> span = values;
                var wrapper = new SpanWrapper<int> { Span = span };
                Mark(SumWrapper(wrapper));
                Mark(SumWrapper(new SpanWrapper<int> { Span = span.Slice(1 + input) }));
                Mark(SumFlat(span));
                Mark(FlatIndexAfter(span));
                Mark(SumPairs(span));
                Mark(SumPairs(span.Slice(1)));
                Mark(SumCursor(span));
                Mark(Copied(wrapper, values[10 + input]));
                Mark(Skipping(wrapper));
                Mark(Shrinking(span));
                Mark(Written(span, values[20]));
                Mark(Written(span, int.MinValue));
                Mark(WrittenNative(span));
                Mark(Wrapping(int.MaxValue - 7 - input, int.MaxValue));
                Mark(Wrapping(-3, 5 + input));
                Mark(BoundThrows(new Box { Length = 9 + input }, 4));
                Mark(BoundThrows(new Box { Length = 3 }, 7));
                Mark(BoundThrowsUnread(new Box { Length = 9 + input }, 4));
                Mark(SumWrapper(default));
                Mark(FlatIndexAfter(default));
                Mark(Written(default, 0));
                Mark(SumPairs(ReadOnlySpan<int>.Empty));
                Mark(SumCursor(default));
                var none = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.NullRef<int>(), 3 + input);
                try { Mark(SumWrapper(new SpanWrapper<int> { Span = none })); } catch (NullReferenceException) { Mark(-1); }
                try { Mark(SumFlat(none)); } catch (NullReferenceException) { Mark(-2); }
                try { Mark(Written(none, 5)); } catch (NullReferenceException) { Mark(-3); }
                try { Mark(SumCursor(none)); } catch (NullReferenceException) { Mark(-4); }
                try { Mark(SumPairs(none)); } catch (NullReferenceException) { Mark(-5); }
                try { Mark(WrittenNative(none)); } catch (NullReferenceException) { Mark(-6); }
                return _trace;
            }
        }
        """;
}
