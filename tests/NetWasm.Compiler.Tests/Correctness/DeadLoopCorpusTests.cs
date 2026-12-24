// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops whose work nothing reads, and their near misses, against desktop .NET 11 at every level: loops that go
// (sums nobody reads, pure Math calls, floating division by zero, nested loops) give the same answers, and loops that
// can throw (integer division, checked arithmetic, a callee that throws on one input), start a type's static
// constructor, store to an array, or leave a value read after them (their counter, an early exit) keep their effects.
// Loops that count in their arguments, written so (a long parameter, which no pass moves to a local) or made by a self
// tail call, go when nothing reads the argument after them and keep it when something does; a short parameter's
// truncating step is no counter. A countdown to zero, which C# tests with brtrue of the counter alone, and a tail call
// that computes both its new arguments before storing either, read and unread, give desktop's answers too. A loop
// that only reads a field or an array's length nothing reads goes when the reference is proven non-null before it (a
// read or a test of it) and throws as desktop does on a null reference it never checked, once it runs at all.
public sealed class DeadLoopCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void DeadLoopsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "DeadLoopCorpus",
            "NetWasm.Correctness.DeadLoops",
            Source,
            [.. Enumerable.Range(0, 35)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.DeadLoops;

        public static class Counter
        {
            public static int Value;
        }

        public sealed class Box
        {
            public int Value;
        }

        public static class Initialized
        {
            public static int Value = 5;

            static Initialized() => Counter.Value++;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                try
                {
                    return input switch
                    {
                        0 => SumRead(10 + input),
                        1 => SumUnread(10 + input),
                        2 => PureCalls(100),
                        3 => FloatingDivision(input),
                        4 => Nested(30),
                        5 => IntegerDivision(input - 5),
                        6 => IntegerDivision(input),
                        7 => CheckedSum(input),
                        8 => CallsThrowing(input + 2),
                        9 => InitializesType(),
                        10 => StoresArray(input),
                        11 => CounterRead(input),
                        12 => EarlyExit(input),
                        13 => CallsThrowing(input),
                        14 => EnclosingBound(),
                        15 => LongDivision(input),
                        16 => SelectedDivisor(input - 16),
                        17 => SelectedDivisor(input),
                        18 => LongArgumentUnread(input),
                        19 => LongArgumentRead(input),
                        20 => Climb(input),
                        21 => ClimbRead(input),
                        22 => ShortArgument((short)input),
                        23 => CountdownUnread(input),
                        24 => CountdownRead(input),
                        25 => TailUnread(input + 100, input),
                        26 => TailRead(input + 100, input),
                        27 => FieldReadLoop(null, 0),
                        28 => FieldReadLoop(null, input),
                        29 => FieldReadLoop(new Box(), input),
                        30 => ReadThenLoop(null, input),
                        31 => ReadThenLoop(new Box { Value = input }, input),
                        32 => LengthLoop(null, input),
                        33 => TestedLoop(null, input),
                        34 => TestedLoop(new Box(), input),
                        _ => throw new ArgumentOutOfRangeException(nameof(input)),
                    };
                }
                catch (DivideByZeroException)
                {
                    return -1;
                }
                catch (OverflowException)
                {
                    return -2;
                }
                catch (InvalidOperationException)
                {
                    return -3;
                }
                catch (NullReferenceException)
                {
                    return -4;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FieldReadLoop(Box? box, int count)
            {
                for (var i = 0; i < count; i++) _ = box!.Value;
                return 8;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadThenLoop(Box? box, int count)
            {
                var value = box!.Value;
                for (var i = 0; i < count; i++) _ = box.Value;
                return value + 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LengthLoop(int[]? numbers, int count)
            {
                for (var i = 0; i < count; i++) _ = numbers!.Length;
                return 10;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TestedLoop(Box? box, int count)
            {
                if (box != null)
                {
                    for (var i = 0; i < count; i++) _ = box.Value;
                }
                return 9;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumRead(int count)
            {
                var sum = 0;
                for (var i = 0; i < count; i++) sum += i;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumUnread(int count)
            {
                var sum = 0;
                for (var i = 0; i < count; i++) sum += i * 3;
                return 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PureCalls(int count)
            {
                for (var i = 0; i < count; i++) _ = Math.Exp(i) + Math.Sqrt(i);
                return 11;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FloatingDivision(int input)
            {
                var value = 0.0;
                for (var i = 0; i < 20; i++) value = i / (input - 3.0);
                return 13;
            }

            // BenchF's Trap: the inner loop's last value, n - 1, is 9 to 14 because the outer counter is 10 to 15.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EnclosingBound()
            {
                var sum = 0.0;
                for (var n = 10; n <= 15; n++)
                {
                    var last = n - 1;
                    for (var i = 0; i <= last; i++) sum += i * 0.5;
                }
                return 19;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(int count)
            {
                var sum = 0L;
                for (var i = 0; i < count; i++)
                {
                    for (var j = 0; j < count; j++) sum += (long)i * j;
                }
                return 17;
            }

            // Throws when the divisor is zero, which leaves the loop in place.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IntegerDivision(int divisor)
            {
                var value = 0;
                for (var i = 0; i < 10; i++) value = 100 / divisor;
                return 19;
            }

            // C# writes a long's small divisor as ldc.i4.s 10; conv.i8: a constant other than 0 and -1, so the loop goes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LongDivision(int input)
            {
                long value = input;
                for (var i = 0; i < 10; i++) value = value / 10;
                return 29;
            }

            // A divisor of 10 or 0 picked before its widening to long: no constant reaches the division on every
            // path, so the loop stays and a zero divisor throws.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SelectedDivisor(int input)
            {
                long value = 100;
                for (var i = 0; i < 10; i++) value = value / (input > 0 ? 10 : 0);
                return 31;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CheckedSum(int input)
            {
                var sum = int.MaxValue - 3;
                for (var i = 0; i < 10; i++) sum = checked(sum + input);
                return 23;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Check(int value) => value == 13 ? throw new InvalidOperationException() : value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CallsThrowing(int input)
            {
                for (var i = 0; i < 3; i++) Check(input + i - 2);
                return 29;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InitializesType()
            {
                var value = 0;
                for (var i = 0; i < 4; i++) value = Initialized.Value;
                return Counter.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoresArray(int input)
            {
                var values = new int[input];
                for (var i = 0; i < values.Length; i++) values[i] = i * i;
                var sum = 0;
                foreach (var value in values) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CounterRead(int input)
            {
                var i = 0;
                for (; i < input * 2; i++) { }
                return i;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EarlyExit(int input)
            {
                var i = 0;
                for (; i < 100; i++)
                {
                    if (i == input + 5) break;
                }
                return i;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LongArgumentUnread(long n)
            {
                long sum = 0;
                while (n < 1000)
                {
                    sum += n;
                    n++;
                }
                return 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LongArgumentRead(long n)
            {
                while (n < 1000) n++;
                return (int)n;
            }

            // Each calls itself, so none is inlined, and none is NoInlining, which keeps its calls.
            private static int Climb(int n) => n >= 1000 ? 7 : Climb(n + 1);

            private static int ClimbRead(int n) => n >= 1000 ? n : ClimbRead(n + 1);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ShortArgument(short n)
            {
                while (n < 1000) n++;
                return 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountdownUnread(int input)
            {
                var i = input + 10;
                while (i != 0) i--;
                return 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CountdownRead(int input)
            {
                var i = input + 10;
                while (i != 0) i--;
                return i + 9;
            }

            private static int TailUnread(int n, int total) => n == 0 ? 7 : TailUnread(n - 1, total + n * 3);

            private static int TailRead(int n, int total) => n == 0 ? total : TailRead(n - 1, total + n * 3);

            public static int Trace() => 0;
        }
        """;
}
