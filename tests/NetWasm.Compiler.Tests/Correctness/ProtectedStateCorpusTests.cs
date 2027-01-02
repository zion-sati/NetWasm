// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// State machines written by hand in protected blocks, against desktop .NET. Where the paths of the states are taken apart, a
// block a machine runs in several states is copied, and what any copy throws must reach the handlers of the block it is of:
// the innermost first, a filter with what it reads, and a finally once. The input says in which state it throws, and what.
public sealed class ProtectedStateCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void MachinesInProtectedBlocksMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ProtectedStates", "NetWasm.Correctness.ProtectedStates", Source, [.. Enumerable.Range(0, 172)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ProtectedStates;

        public sealed class FirstException(int at) : Exception
        {
            public int At = at;
        }

        public sealed class SecondException : Exception;

        public sealed class Steps(int count) : IEnumerable<int>, IEnumerator<int>
        {
            private int _at = -1;

            public int Current => _at;

            object IEnumerator.Current => _at;

            public IEnumerator<int> GetEnumerator() => this;

            IEnumerator IEnumerable.GetEnumerator() => this;

            public bool MoveNext() => ++_at < count;

            public void Reset() => _at = -1;

            public void Dispose() => EntryPoint.Log(400 + _at);
        }

        public static class EntryPoint
        {
            private static int s_log;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_log = 17;
                // Shapes of their own: the machine alone, before the last try in the outer one, and before one no single way leaves.
                var (from, shapes, places) = input < 60 ? (0, 5, 6) : input < 140 ? (60, 5, 8) : (140, 2, 8);
                var at = input - from;
                var refused = at / shapes % places - 1;
                var second = at >= shapes * places;
                try
                {
                    Log(from > 0 ? BeforeTheLast(at % shapes + (from == 140 ? 5 : 0), refused, second) : (at % shapes) switch
                    {
                        0 => Caught(refused, second),
                        1 => Filtered(refused, second),
                        2 => Nested(refused, second),
                        3 => InnerEndsWithOuter(refused, second),
                        _ => AfterItsTry(refused, second),
                    });
                }
                catch (FirstException exception)
                {
                    Log(1000 + exception.At);
                }
                catch (SecondException)
                {
                    Log(2000);
                }
                return s_log;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Log(int value) => s_log = unchecked(s_log * 31 + value);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Step(int number, int refused, bool second)
            {
                Log(number);
                if (number == refused) throw second ? new SecondException() : new FirstException(number);
                return number + 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Caught(int refused, bool second)
            {
                var number = 0;
                try
                {
                    number = Step(number, refused, second);
                    var state = 0;
                    while (true)
                    {
                        if (state == 0) state = 1;
                        else if (state == 1) state = 2;
                        else break;
                        number = Step(number, refused, second);
                    }
                    Log(7);
                }
                catch (FirstException exception)
                {
                    number = 100 + number * 10 + exception.At;
                }
                finally
                {
                    Log(number);
                }
                return number;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Filtered(int refused, bool second)
            {
                var number = 0;
                try
                {
                    number = Step(number, refused, second);
                    var state = 5;
                    while (true)
                    {
                        if (state == 5) state = 6;
                        else if (state == 6) state = 8;
                        else return number;
                        number = Step(number, refused, second);
                    }
                }
                catch (FirstException exception) when (Matches(exception, number))
                {
                    return -number;
                }
            }

            private static bool Matches(FirstException exception, int number)
            {
                Log(300 + number);
                return exception.At == 1;
            }

            // The machine is in the outer try, and in one of its states it steps in the inner one.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(int refused, bool second)
            {
                var number = 0;
                try
                {
                    number = Step(number, refused, second);
                    var state = 0;
                    while (true)
                    {
                        if (state == 0) state = 1;
                        else if (state == 1) state = 2;
                        else break;
                        number = Step(number, refused, second);
                        try
                        {
                            number = Step(number, refused, second);
                        }
                        catch (SecondException)
                        {
                            number += 40;
                        }
                    }
                }
                catch (FirstException exception)
                {
                    number = -number - exception.At;
                }
                return number;
            }

            // The last block of the inner try is the last of the outer one too.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InnerEndsWithOuter(int refused, bool second)
            {
                var number = 0;
                try
                {
                    try
                    {
                        number = Step(number, refused, second);
                        var state = 0;
                        while (true)
                        {
                            if (state == 0) state = 1;
                            else if (state == 1) state = 2;
                            else return number;
                            number = Step(number, refused, second);
                        }
                    }
                    catch (SecondException)
                    {
                        Log(500 + number);
                        throw;
                    }
                }
                catch (Exception) when (number == 2)
                {
                    return 600;
                }
                finally
                {
                    Log(700 + number);
                }
            }

            // The machine is before the last try in the outer one: what it throws is not the inner handler's. The outer try ends with
            // that handler where nothing goes on after it, as where the inner try returns.
            private static int BeforeTheLast(int which, int refused, bool second) => which switch
            {
                0 => BeforeAFinally(refused, second),
                1 => BeforeAForeach(refused, second),
                2 => BeforeACatch(refused, second),
                3 => BeforeAFilter(refused, second),
                4 => BetweenTwo(refused, second),
                5 => BeforeTwoExits(refused, second),
                _ => BeforeThrows(refused, second),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BeforeAFinally(int refused, bool second)
            {
                var number = 0;
                try
                {
                    number = Step(number, refused, second);
                    var state = 0;
                    while (true)
                    {
                        if (state == 0) state = 1;
                        else if (state == 1) state = 2;
                        else break;
                        number = Step(number, refused, second);
                    }
                    Log(7);
                    if (number > refused + 2) Log(8);
                    try
                    {
                        number = Step(number, refused, second);
                        return number;
                    }
                    finally
                    {
                        Log(800 + number);
                    }
                }
                catch (FirstException exception)
                {
                    number = -number * 10 - exception.At;
                }
                return number;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BeforeAForeach(int refused, bool second)
            {
                var number = 0;
                try
                {
                    number = Step(number, refused, second);
                    var state = 0;
                    while (true)
                    {
                        if (state == 0) state = 1;
                        else if (state == 1) state = 2;
                        else break;
                        number = Step(number, refused, second);
                    }
                    if (number > refused + 2) Log(8);
                    foreach (var step in new Steps(2)) number = Step(number, refused, second) + step - step;
                }
                catch (FirstException exception)
                {
                    number = -number * 10 - exception.At;
                }
                return number;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BeforeACatch(int refused, bool second)
            {
                var number = 0;
                try
                {
                    number = Step(number, refused, second);
                    var state = 0;
                    while (true)
                    {
                        if (state == 0) state = 1;
                        else if (state == 1) state = 2;
                        else break;
                        number = Step(number, refused, second);
                    }
                    if (number > refused + 2) Log(8);
                    try
                    {
                        number = Step(number, refused, second);
                        return number;
                    }
                    catch (SecondException)
                    {
                        return number + 40;
                    }
                }
                catch (Exception exception)
                {
                    number = -number * 10 - (exception is FirstException first ? first.At : 9);
                }
                return number;
            }

            // The last try is left for two places, so nothing follows its handler in the outer one.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BeforeTwoExits(int refused, bool second)
            {
                var number = 0;
                try
                {
                    number = Step(number, refused, second);
                    var state = 0;
                    while (true)
                    {
                        if (state == 0) state = 1;
                        else if (state == 1) state = 2;
                        else break;
                        number = Step(number, refused, second);
                    }
                    if (number > refused + 2) Log(8);
                    try
                    {
                        number = Step(number, refused, second);
                        if (refused > 4) goto more;
                        return number;
                    }
                    catch (SecondException)
                    {
                        return number + 40;
                    }
                }
                catch (Exception exception)
                {
                    number = -number * 10 - (exception is FirstException first ? first.At : 9);
                }
                return number;
            more:
                Log(6);
                return number + 1;
            }

            // The last try is left by what it throws alone.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BeforeThrows(int refused, bool second)
            {
                var number = 0;
                try
                {
                    number = Step(number, refused, second);
                    var state = 0;
                    while (true)
                    {
                        if (state == 0) state = 1;
                        else if (state == 1) state = 2;
                        else break;
                        number = Step(number, refused, second);
                    }
                    if (number > refused + 2) Log(8);
                    try
                    {
                        number = Step(number, refused, second);
                        throw new FirstException(number + 20);
                    }
                    catch (SecondException)
                    {
                        Log(number);
                        throw;
                    }
                }
                catch (Exception exception)
                {
                    number = -number * 10 - (exception is FirstException first ? first.At : 9);
                }
                return number;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BeforeAFilter(int refused, bool second)
            {
                var number = 0;
                try
                {
                    number = Step(number, refused, second);
                    var state = 0;
                    while (true)
                    {
                        if (state == 0) state = 1;
                        else if (state == 1) state = 2;
                        else break;
                        number = Step(number, refused, second);
                    }
                    if (number > refused + 2) Log(8);
                    try
                    {
                        number = Step(number, refused, second);
                    }
                    catch (FirstException exception) when (Matches(exception, number) || number == 3)
                    {
                        number += 60;
                    }
                }
                finally
                {
                    Log(900 + number);
                }
                return number;
            }

            // The outer try has blocks of its own between the two in it, and each step of the machine makes the array that every
            // handler reads.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BetweenTwo(int refused, bool second)
            {
                var number = 0;
                var kept = new int[] { 5 };
                try
                {
                    try
                    {
                        number = Step(number, refused, second);
                    }
                    catch (FirstException)
                    {
                        number = 1;
                    }
                    var state = 0;
                    while (true)
                    {
                        if (state == 0) state = 1;
                        else if (state == 1) state = 2;
                        else break;
                        kept = [kept[0] + number, kept.Length];
                        number = Step(number, refused, second);
                    }
                    if (number > refused + 2) Log(8);
                    try
                    {
                        number = Step(number, refused, second);
                        return number;
                    }
                    finally
                    {
                        Log(800 + number + kept[0]);
                    }
                }
                catch (Exception exception)
                {
                    number = -number * 10 - (exception is FirstException first ? first.At : 9) + kept[0];
                }
                finally
                {
                    Log(900 + number + kept[0]);
                }
                return number;
            }

            // The machine goes on after the try, where no handler must catch what it throws.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AfterItsTry(int refused, bool second)
            {
                var number = 0;
                var state = 0;
                try
                {
                    number = Step(number, refused, second);
                    while (state < 2)
                    {
                        if (state == 0) state = 1;
                        else state = 2;
                        number = Step(number, refused, second);
                    }
                }
                catch (FirstException exception)
                {
                    number = 50 + exception.At;
                }
                while (true)
                {
                    if (state == 2) state = 3;
                    else if (state == 3) state = 4;
                    else return number;
                    number = Step(number, refused, second);
                }
            }
        }
        """;
}
