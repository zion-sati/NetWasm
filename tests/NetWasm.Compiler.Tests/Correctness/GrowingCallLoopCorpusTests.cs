// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over a struct local's fields, against desktop .NET, with a path that calls a method given the struct's address, as a
// builder's growth is: one that is done with the address when it returns, and ones that leave it somewhere.
// They write fields out in full, as an inlined method does: `field += value` goes through the field's address instead, which
// keeps the field in memory.
public sealed class GrowingCallLoopCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsWithACallThatGrowsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("GrowingCallLoops", "NetWasm.Correctness.GrowingCallLoops", Source, [.. Enumerable.Range(0, 24)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Diagnostics.CodeAnalysis;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.GrowingCallLoops;

        // Grows into arrays its own inline array holds.
        public ref struct Builder<T>
        {
            private Segments _segments;
            private Span<T> _current;
            private int _segmentsCount;
            private int _finished;
            private int _count;

            public Builder(Span<T> first) => _current = first;

            public int Count => _finished + _count;

            public int Segmented => _segmentsCount;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Add(T item)
            {
                Span<T> current = _current;
                int count = _count;
                if ((uint)count < (uint)current.Length)
                {
                    current[count] = item;
                    _count++;
                }
                else
                {
                    AddSlow(item);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void AddSlow(T item)
            {
                Expand();
                _current[0] = item;
                _count = 1;
            }

            private void Expand()
            {
                _finished += _current.Length;
                _current = _segments[_segmentsCount] = new T[Math.Max(4, _current.Length * 2)];
                _segmentsCount++;
            }

            public T Last(int back) => _count > back ? _current[_count - 1 - back] : _segments[_segmentsCount - 2][^(back - _count + 1)];

            [InlineArray(12)]
            private struct Segments
            {
                private T[] _first;
            }
        }

        public ref struct Holder
        {
            public Span<int> View;
            public ref int One;

            public Holder(Span<int> view)
            {
                View = view;
                One = ref view[0];
            }
        }

        // Its first four fields lie one after the other.
        [StructLayout(LayoutKind.Sequential)]
        public ref struct Cursor
        {
            public int Count;
            public int Limit;
            public int Steps;
            public int Sum;
            public Span<int> View;
            public Holder Held;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public Cursor(int limit, bool own)
            {
                Limit = limit;
                if (own) View = MemoryMarshal.CreateSpan(ref Count, 4);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Look() => View = MemoryMarshal.CreateSpan(ref Count, 4);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Grow()
            {
                Limit += 3;
                Steps++;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void GrowAndLook()
            {
                Limit += 3;
                View = MemoryMarshal.CreateSpan(ref Count, 4);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void GrowAndGive(out Span<int> view)
            {
                Limit += 3;
                view = MemoryMarshal.CreateSpan(ref Count, 4);
            }

            [UnscopedRef]
            [MethodImpl(MethodImplOptions.NoInlining)]
            public ref int GrowAndReturn()
            {
                Limit += 3;
                return ref Sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public unsafe void GrowAndPoint()
            {
                Limit += 3;
                EntryPoint.Pointer = (nint)Unsafe.AsPointer(ref Count);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void GrowAndCarry()
            {
                Limit += 3;
                Take(MemoryMarshal.CreateSpan(ref Count, 4));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void Take(Span<int> view) => View = EntryPoint.Same(view);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void GrowAndRead()
            {
                Limit += 3;
                var holder = new Holder(MemoryMarshal.CreateSpan(ref Count, 4));
                View = holder.View;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void GrowAndCopy()
            {
                Limit += 3;
                var holder = new Holder(MemoryMarshal.CreateSpan(ref Count, 4));
                Held = holder;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void GrowAndFail(int step)
            {
                Limit += 3;
                if (step > 9) throw new InvalidOperationException();
                Steps++;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Row
        {
            public int A;
            public int B;
            public int C;
            public int D;
        }

        public static class EntryPoint
        {
            public static nint Pointer;

            public static int Trace() => 0;

            public static int Run(int input) => input switch
            {
                0 => Ints(5),
                1 => Ints(500),
                2 => Texts(5),
                3 => Texts(300),
                4 => Plain(40),
                5 => ConstructorLooks(40),
                6 => EarlierCallLooks(40),
                7 => OtherLooks(40),
                8 => GrowthLooks(40),
                9 => GrowthGives(40),
                10 => GrowthReturns(40),
                11 => GrowthPoints(40),
                12 => GrowthCarries(40),
                13 => GrowthReads(40),
                14 => GrowthCopies(40),
                15 => FailsInAFinally(40),
                16 => FailsInALoop(40),
                17 => NeighborsWritten(40),
                18 => NeighborsRead(40),
                19 => NeighborsWritten(3),
                20 => Nested(12),
                21 => EveryOther(40),
                22 => Pairs(200),
                _ => Lambda(100),
            };

            private static int Mix(int hash, int value) => hash * 31 + value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static Span<int> Same(Span<int> view) => view;

            private static int Ints(int count)
            {
                Span<int> first = stackalloc int[8];
                var builder = new Builder<int>(first);
                for (var i = 0; i < count; i++)
                    if (i % 3 != 1) builder.Add(i * 7);
                return Mix(Mix(Mix(builder.Count, builder.Segmented), builder.Last(0)), builder.Last(2));
            }

            private static int Texts(int count)
            {
                var builder = new Builder<string>(new string[2]);
                var hash = 0;
                for (var i = 0; i < count; i++)
                {
                    var text = "t" + i.ToString();
                    if (text.Length != 2) builder.Add(text);
                    hash += text.Length;
                }
                return builder.Count == 0 ? hash : Mix(Mix(hash, builder.Count), builder.Last(0).Length + builder.Last(1)[^1]);
            }

            private static int Pairs(int count)
            {
                var texts = new Builder<string>(new string[1]);
                var numbers = new Builder<long>(new long[3]);
                for (var i = 0; i < count; i++)
                {
                    if ((i & 1) == 0) texts.Add(i.ToString());
                    else numbers.Add(i * 5L);
                }
                return Mix(Mix(Mix(texts.Count, numbers.Count), texts.Last(1).Length), (int)numbers.Last(1));
            }

            private static int Plain(int count)
            {
                var cursor = new Cursor(3, false);
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                    }
                    else cursor.Grow();
                }
                return End(ref cursor);
            }

            private static int End(ref Cursor cursor) =>
                Mix(Mix(Mix(cursor.Count, cursor.Limit), cursor.Steps), cursor.Sum);

            private static int ConstructorLooks(int count)
            {
                Cursor cursor = new Cursor(3, true);
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        var view = cursor.View;
                        if (i % 5 == 0) view[3] += 100;
                    }
                    else cursor.Grow();
                }
                return End(ref cursor);
            }

            private static int EarlierCallLooks(int count)
            {
                var cursor = new Cursor(3, false);
                cursor.Look();
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        var view = cursor.View;
                        if (i % 5 == 0) view[3] += 100;
                    }
                    else cursor.Grow();
                }
                return End(ref cursor);
            }

            private static int OtherLooks(int count)
            {
                var cursor = new Cursor(3, false);
                var holder = new Holder(MemoryMarshal.CreateSpan(ref cursor.Count, 4));
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        if (i % 5 == 0) holder.View[3] += 100;
                    }
                    else cursor.Grow();
                }
                return Mix(End(ref cursor), holder.One);
            }

            private static int GrowthLooks(int count)
            {
                var cursor = new Cursor(3, false);
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        var view = cursor.View;
                        if (view.Length != 0) view[3] += 100;
                    }
                    else cursor.GrowAndLook();
                }
                return End(ref cursor);
            }

            private static int GrowthGives(int count)
            {
                var cursor = new Cursor(3, false);
                Span<int> view = default;
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        if (view.Length != 0) view[3] += 100;
                    }
                    else cursor.GrowAndGive(out view);
                }
                return End(ref cursor);
            }

            private static int GrowthReturns(int count)
            {
                var cursor = new Cursor(3, false);
                var other = 0;
                ref var sum = ref other;
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        sum += 100;
                    }
                    else sum = ref cursor.GrowAndReturn();
                }
                return Mix(End(ref cursor), other);
            }

            private static unsafe int GrowthPoints(int count)
            {
                Pointer = 0;
                var cursor = new Cursor(3, false);
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        if (Pointer != 0) ((int*)Pointer)[3] += 100;
                    }
                    else cursor.GrowAndPoint();
                }
                return End(ref cursor);
            }

            private static int GrowthCarries(int count)
            {
                var cursor = new Cursor(3, false);
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        var view = cursor.View;
                        if (view.Length != 0) view[3] += 100;
                    }
                    else cursor.GrowAndCarry();
                }
                return End(ref cursor);
            }

            private static int GrowthReads(int count)
            {
                var cursor = new Cursor(3, false);
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        var view = cursor.View;
                        if (view.Length != 0) view[3] += 100;
                    }
                    else cursor.GrowAndRead();
                }
                return End(ref cursor);
            }

            private static int GrowthCopies(int count)
            {
                var cursor = new Cursor(3, false);
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        var view = cursor.Held.View;
                        if (view.Length != 0) view[3] += 100;
                    }
                    else cursor.GrowAndCopy();
                }
                return End(ref cursor);
            }

            private static int FailsInAFinally(int count)
            {
                var hash = 0;
                try
                {
                    Fails(count, ref hash);
                }
                catch (InvalidOperationException)
                {
                    hash = Mix(hash, 7);
                }
                return hash;
            }

            private static void Fails(int count, ref int hash)
            {
                var cursor = new Cursor(3, false);
                try
                {
                    for (var i = 0; i < count; i++)
                    {
                        if (cursor.Count < cursor.Limit)
                        {
                            cursor.Sum = cursor.Sum + i;
                            cursor.Count = cursor.Count + 1;
                        }
                        else cursor.GrowAndFail(i);
                    }
                }
                finally
                {
                    hash = End(ref cursor);
                }
            }

            private static int FailsInALoop(int count)
            {
                var cursor = new Cursor(3, false);
                var hash = 0;
                for (var i = 0; i < count; i++)
                {
                    if (cursor.Count < cursor.Limit)
                    {
                        cursor.Sum = cursor.Sum + i;
                        cursor.Count = cursor.Count + 1;
                        continue;
                    }
                    try
                    {
                        cursor.GrowAndFail(i);
                    }
                    catch (InvalidOperationException)
                    {
                        hash = Mix(hash, cursor.Limit);
                    }
                    finally
                    {
                        hash = Mix(hash, cursor.Count);
                    }
                }
                return Mix(hash, End(ref cursor));
            }

            // Given one field, writes the ones next to it, and is done with the address.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void WriteOn(ref int field, int value)
            {
                Unsafe.Add(ref field, 1) += value;
                MemoryMarshal.CreateSpan(ref field, 4)[2] = value;
            }

            private static int NeighborsWritten(int count)
            {
                Row row = default;
                row.B = 2;
                for (var i = 0; i < count; i++)
                {
                    if (row.A < row.B)
                    {
                        row.A = row.A + 1;
                        row.C = row.C + i;
                    }
                    else WriteOn(ref row.A, i);
                }
                return Mix(Mix(row.A, row.B), row.C);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadOn(ref int field) => MemoryMarshal.CreateSpan(ref field, 4)[2] + Unsafe.Add(ref field, 3);

            private static int NeighborsRead(int count)
            {
                Row row = default;
                var hash = 0;
                for (var i = 0; i < count; i++)
                {
                    row.C = row.C + i;
                    row.D = row.D ^ row.C;
                    if (i % 7 == 3) hash = Mix(hash, ReadOn(ref row.A));
                }
                return Mix(Mix(hash, row.C), row.D);
            }

            // The inner loop's call runs on each of its iterations.
            private static int Nested(int count)
            {
                Row row = default;
                row.B = 1;
                for (var i = 0; i < count; i++)
                {
                    row.A = row.A + row.B;
                    for (var j = 0; j < i; j++) WriteOn(ref row.A, j);
                    row.D = row.D + row.C;
                }
                return Mix(Mix(Mix(row.A, row.B), row.C), row.D);
            }

            private static int EveryOther(int count)
            {
                Row row = default;
                for (var i = 0; i < count; i++)
                {
                    row.A = row.A + row.B;
                    if ((i & 1) == 0) WriteOn(ref row.A, i);
                    row.D = row.D + row.C;
                }
                return Mix(Mix(Mix(row.A, row.B), row.C), row.D);
            }

            private static int Lambda(int count)
            {
                Func<int, string> name = static value => new string('x', value % 5);
                var builder = new Builder<string>(new string[1]);
                foreach (var value in new int[count])
                {
                    var text = name(builder.Count);
                    if (text.Length != 3 || builder.Count % 2 == 0) builder.Add(text);
                    else builder.Add(null);
                }
                return Mix(builder.Count, builder.Last(1)?.Length ?? -1);
            }
        }
        """;
}
