// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Calls to methods that do nothing but return, whose results nothing reads, and their near misses, against desktop
// .NET 11 at every level. A [MethodImpl(NoInlining)] static method of numbers that only computes (a chain of them, a
// counted loop, a floating division, a Math call, a generic one) may be dropped where its result is unread, and the
// program answers as desktop does: an argument that can throw still throws, before the call would have run. A callee
// that can throw (checked arithmetic, an allocation of a negative length, an array read out of range, an explicit
// throw), writes a static field, reads a field of a type with a static constructor, is a method of a type whose
// static constructor its call runs, calls a method that writes, recurses, has a loop not proven to end or a protected
// region keeps its effect. A call that takes a reference keeps it alive as desktop does, so an object's finalizer has
// not run when the call would have, under GC stress too. A result that is read is returned.
public sealed class EffectFreeCallCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void EffectFreeCallsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "EffectFreeCallCorpus",
            "NetWasm.Correctness.EffectFreeCalls",
            Source,
            [.. Enumerable.Range(0, 25)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.EffectFreeCalls;

        public static class Bumped
        {
            public static int Value;
        }

        public static class Initialized
        {
            public static int Seen;
        }

        public static class WithInitializer
        {
            public static int Value = 5;

            static WithInitializer() => Initialized.Seen += 10;
        }

        public static class Relayed
        {
            public static int Value;
        }

        public static class TickerLog
        {
            public static int Started;
        }

        public static class Ticker
        {
            static Ticker() => TickerLog.Started += 1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Compute(int value) => value + 1;
        }

        public sealed class Tracked
        {
            public static int Finalized;

            ~Tracked() => Finalized++;
        }

        public static class EntryPoint
        {
            private static readonly int[] Numbers = [1, 2, 3];

            public static int Run(int input)
            {
                try
                {
                    return input switch
                    {
                        0 => UnreadPure(input),
                        1 => UnreadPureOfDivision(input),
                        2 => UnreadVoidOfDivision(input),
                        3 => UnreadCountedLoop(input),
                        4 => UnreadChecked(input),
                        5 => UnreadStaticWrite(input),
                        6 => UnreadInitializerRun(input),
                        7 => UnreadRecursion(input),
                        8 => UnreadChain(input),
                        9 => KeptAliveByCall(input),
                        10 => ReadPure(input),
                        11 => UnreadFloatingDivision(input),
                        12 => UnreadMath(input),
                        13 => UnreadAllocation(input - 14),
                        14 => UnreadElement(input),
                        15 => UnreadUnprovenLoop(input),
                        16 => UnreadProtected(input),
                        17 => UnreadThrow(input),
                        18 => UnreadGeneric(input),
                        19 => UnreadPureInLoop(input),
                        20 => UnreadPureOfDivision(int.MinValue + input - 20, -1),
                        21 => UnreadStaticConstructorRun(input),
                        22 => UnreadRelayedWrite(input),
                        23 => SearchExcept(input),
                        24 => SearchAny(input),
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
                catch (ArithmeticException)
                {
                    return -6;
                }
                catch (IndexOutOfRangeException)
                {
                    return -4;
                }
                catch (ArgumentException)
                {
                    return -7;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Pure(int value) => value * 7 + 3;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Sink(int value)
            {
                var unused = value * 5;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumTo(int bound)
            {
                var sum = 0;
                for (var index = 0; index < bound; index++) sum += index;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CheckedSquare(int value) => checked(value * value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Bump(int value) => Bumped.Value += value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadInitialized() => WithInitializer.Value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Factorial(int value) => value <= 1 ? 1 : value * Factorial(value - 1);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Inner(int value) => value ^ 0x55;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Middle(int value) => Inner(value) + Inner(value + 1);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Outer(int value) => Middle(value) * 3;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Take(Tracked tracked) => 1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double Ratio(int value) => 1.0 / (value - 11);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double Root(int value) => Math.Sqrt(value) + Math.Exp(value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Allocate(int length) => new int[length].Length;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Element(int index) => Numbers[index];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Collatz(int value)
            {
                var steps = 0;
                while (value != 1)
                {
                    value = (value & 1) == 0 ? value / 2 : value * 3 + 1;
                    steps++;
                }

                return steps;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Protected(int value)
            {
                try
                {
                    return value + 1;
                }
                finally
                {
                    Bumped.Value += 100;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Guard(int value) =>
                value == 17 ? throw new ArgumentException("seventeen", nameof(value)) : value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T Identity<T>(T value) => value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadPure(int input)
            {
                _ = Pure(input);
                return input + 1;
            }

            // The call goes; its argument's division by zero still throws.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadPureOfDivision(int input)
            {
                _ = Pure(10 / (input - 1));
                return input;
            }

            // int.MinValue / -1 throws OverflowException on desktop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadPureOfDivision(int dividend, int divisor)
            {
                _ = Pure(dividend / divisor);
                return divisor;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadVoidOfDivision(int input)
            {
                Sink(10 / (input - 2));
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadCountedLoop(int input)
            {
                _ = SumTo(input * 1000);
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadChecked(int input)
            {
                _ = CheckedSquare(int.MaxValue - input);
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadStaticWrite(int input)
            {
                _ = Bump(input);
                return Bumped.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadInitializerRun(int input)
            {
                _ = ReadInitialized();
                return Initialized.Seen + input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadRecursion(int input)
            {
                _ = Factorial(input);
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadChain(int input)
            {
                _ = Outer(input);
                return input * 2;
            }

            // Desktop keeps the object alive until the call that takes it: its finalizer has not run there.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int KeptAliveByCall(int input)
            {
                var tracked = new Tracked();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                _ = Take(tracked);
                return Tracked.Finalized * 100 + input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadPure(int input) => Pure(input);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadFloatingDivision(int input)
            {
                _ = Ratio(input);
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadMath(int input)
            {
                _ = Root(input);
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadAllocation(int length)
            {
                _ = Allocate(length);
                return length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadElement(int input)
            {
                _ = Element(input);
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadUnprovenLoop(int input)
            {
                _ = Collatz(input);
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadProtected(int input)
            {
                _ = Protected(input);
                return Bumped.Value + input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadThrow(int input)
            {
                _ = Guard(input);
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadGeneric(int input)
            {
                _ = Identity(input * 3);
                _ = Identity((long)input);
                return input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadPureInLoop(int input)
            {
                var total = input;
                for (var index = 0; index < input; index++) _ = Pure(index);
                return total;
            }

            // Calling a method of a type with a static constructor runs it first.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadStaticConstructorRun(int input)
            {
                _ = Ticker.Compute(input);
                return TickerLog.Started * 1000 + input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Record(int value) => Relayed.Value += value;

            // Does nothing itself but call a method that writes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Relay(int value) => Record(value) + 1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadRelayedWrite(int input)
            {
                _ = Relay(input);
                return Relayed.Value;
            }

            // CoreLib's searches for more than five values build an ASCII bitmap through a pointer and an out argument.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SearchExcept(int input)
            {
                var text = "hello world, hello again and again " + input;
                return text.AsSpan().IndexOfAnyExcept("helo wrdagin,") * 100 + text.AsSpan().IndexOfAnyExcept("abcdefgh");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SearchAny(int input)
            {
                var text = "the quick brown fox jumps over the lazy dog " + input;
                return text.AsSpan().IndexOfAny("zyxwvu") * 100 + text.AsSpan().LastIndexOfAny("qkbfjm");
            }

            public static int Trace() => 0;
        }
        """;
}
