// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A loop left in several ways, in a method that has protected blocks: beside one, inside a protected block, a catch, a
// finally, a filter's method or a nested protected block, first in one, left out of two at once, inside a loop, around a
// protected block, in an iterator and in async code that stops inside the loop. Every preset against desktop.
public sealed class LoopLeftInSeveralWaysCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void EachWayRunsItsOwnCode(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "LoopLeftInSeveralWaysCorpus" + optimization,
            "NetWasm.Correctness.LoopLeftInSeveralWays",
            Source,
            [.. Enumerable.Range(0, 15)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
        });

    internal const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;

        namespace NetWasm.Correctness.LoopLeftInSeveralWays;

        public static class EntryPoint
        {
            private static int Closed;

            private static void Risk(int value)
            {
                if (value % 3 == 1) throw new InvalidOperationException();
                if (value % 7 == 2) throw new ArgumentException();
            }

            private static int Beside(int[] numbers, int n)
            {
                var sum = 0;
                try { Risk(n); } catch (InvalidOperationException) { sum = 1; }
                foreach (var x in numbers)
                {
                    if (x == n) { sum += 100; break; }
                    if (x == 90) throw new FormatException();
                    if (x > 80) return sum;
                    sum += x;
                }
                return sum * 3;
            }

            private static int Meeting(int[] numbers, int n)
            {
                var sum = 0;
                for (var i = 0; ; i++)
                {
                    if (i == numbers.Length) { sum += 7; goto done; }
                    if (numbers[i] == n) { sum *= 5; goto done; }
                    if (numbers[i] == 90) goto last;
                    sum += numbers[i];
                }
                done: sum ^= 11;
                last:
                try { Risk(sum); } catch (InvalidOperationException) { sum++; }
                return sum;
            }

            private static int InATry(int[] numbers, int n)
            {
                var sum = 0;
                try
                {
                    try { Risk(n + 1); } finally { Closed++; }
                    foreach (var x in numbers)
                    {
                        if (x == n) { sum += 100; break; }
                        if (x == 90) throw new FormatException();
                        if (x > 80) return sum;
                        if (x == 8) goto after;
                        sum += x;
                    }
                    sum *= 3;
                }
                catch (FormatException) { sum += 40; }
                sum++;
                after: return sum;
            }

            private static int InACatch(int[] numbers, int n)
            {
                var sum = 0;
                try { Risk(1); }
                catch (InvalidOperationException)
                {
                    try { Risk(n); } catch (ArgumentException) { sum = 2; } catch (InvalidOperationException) { sum = 5; }
                    foreach (var x in numbers)
                    {
                        if (x == n) { sum += 100; break; }
                        if (x == 90) throw;
                        if (x > 80) return sum;
                        if (x == 8) goto after;
                        sum += x;
                    }
                    sum *= 3;
                }
                sum++;
                after: return sum;
            }

            private static int InAFinally(int[] numbers, int n)
            {
                var sum = 0;
                try { sum = n; Risk(n); }
                catch (ArgumentException) { sum = 9; }
                finally
                {
                    try { Risk(n + 2); } catch (ArgumentException) { Closed++; } catch (InvalidOperationException) { }
                    foreach (var x in numbers)
                    {
                        if (x == n) { sum += 100; break; }
                        if (x == 90) throw new FormatException();
                        if (x > 80) { sum++; goto after; }
                        sum += x;
                    }
                    sum *= 3;
                    after: Closed += sum;
                }
                return sum;
            }

            private static int LastInAFinally(int[] numbers, int n)
            {
                var sum = 0;
                try { sum = n; }
                finally
                {
                    try { Risk(n); } catch (ArgumentException) { Closed++; } catch (InvalidOperationException) { }
                    foreach (var x in numbers)
                    {
                        if (x == n) { sum += 100; break; }
                        if (x == 90) throw new FormatException();
                        if (x > 80) { sum++; break; }
                        sum += x;
                    }
                }
                return sum;
            }

            private static bool Matches(int[] numbers, int n)
            {
                foreach (var x in numbers)
                {
                    if (x == n) return true;
                    if (x == 90) throw new FormatException();
                    if (x > 80) return false;
                    Closed += x;
                }
                return Closed % 2 == 0;
            }

            private static int InAFilter(int[] numbers, int n)
            {
                var sum = 0;
                try { try { Risk(1); } finally { sum += 2; } }
                catch (InvalidOperationException) when (Matches(numbers, n)) { sum += 10; }
                catch (InvalidOperationException) { sum += 20; }
                return sum;
            }

            private static int First(int[] numbers, int n)
            {
                var sum = 0;
                var i = 0;
                try
                {
                    while (true)
                    {
                        if (i == numbers.Length) { sum += 7; break; }
                        var x = numbers[i++];
                        if (x == n) { sum += 100; break; }
                        if (x == 90) throw new FormatException();
                        if (x > 80) return sum;
                        sum += x;
                    }
                    try { Risk(sum); } catch (InvalidOperationException) { sum++; }
                }
                finally { Closed += sum; }
                return sum;
            }

            private static int OutOfTwo(int[] numbers, int n)
            {
                var sum = 0;
                try
                {
                    try
                    {
                        try { Risk(n); } catch (InvalidOperationException) { sum = 1; }
                        foreach (var x in numbers)
                        {
                            if (x == n) goto after;
                            if (x == 90) goto between;
                            if (x > 80) return sum;
                            if (x == 8) break;
                            sum += x;
                        }
                        sum += 4;
                    }
                    finally { Closed += 3; }
                    sum += 6;
                    between: sum ^= 5;
                }
                finally { Closed += 5; }
                sum *= 7;
                after: return sum + Closed;
            }

            private static int TwoLoops(int[] numbers, int n)
            {
                var sum = 0;
                try { Risk(n); } catch (ArgumentException) { sum = 1; } catch (InvalidOperationException) { sum = 2; }
                foreach (var x in numbers)
                {
                    if (x == 90) throw new FormatException();
                    foreach (var y in numbers)
                    {
                        if (y == n) { sum += 3; break; }
                        if (x + y == n + 11) goto after;
                        if (y > 80) return sum;
                        sum += y;
                    }
                    if (sum % 5 == 0) break;
                    sum ^= x;
                }
                sum += 9;
                after: return sum;
            }

            private static int LoopAfterLoop(int[] numbers, int n)
            {
                var sum = 0;
                try { Risk(n); } catch (ArgumentException) { sum = 1; } catch (InvalidOperationException) { sum = 2; }
                foreach (var x in numbers)
                {
                    if (x == n)
                    {
                        foreach (var y in numbers)
                        {
                            if (y == 90) throw new FormatException();
                            if (y == 8) { sum *= 2; break; }
                            if (y > 80) return sum;
                            sum += y;
                        }
                        goto after;
                    }
                    if (x == 90) break;
                    sum += x;
                }
                sum += 9;
                after: return sum;
            }

            private static int AroundATry(int[] numbers, int n)
            {
                var sum = 0;
                foreach (var x in numbers)
                {
                    if (x == n) { sum += 100; break; }
                    try { Risk(x); if (x > 80) return sum; sum += x; }
                    catch (ArgumentException) { sum++; break; }
                    catch (InvalidOperationException) { if (x == 90) throw new FormatException(); }
                    foreach (var y in numbers)
                    {
                        if (y == n) { sum += 3; break; }
                        if (y == 90) goto after;
                        sum += y;
                    }
                }
                sum *= 3;
                after: return sum;
            }

            private static IEnumerable<int> Stream(int[] numbers, int n)
            {
                try
                {
                    foreach (var x in numbers)
                    {
                        if (x == n) { yield return 100; break; }
                        if (x == 90) throw new FormatException();
                        if (x > 80) yield break;
                        foreach (var y in numbers)
                        {
                            if (y == n) break;
                            if (y == 90) yield break;
                            if (y != 8) Closed += y;
                            else yield return x + y;
                        }
                        yield return x;
                    }
                    yield return 7;
                }
                finally { Closed++; }
            }

            private static int Iterated(int[] numbers, int n)
            {
                var sum = 0;
                foreach (var x in Stream(numbers, n)) { if (sum > 200) break; sum = sum * 3 + x; }
                return sum;
            }

            private static async Task<int> Later(int value)
            {
                if (value % 2 == 0) await new Pause();
                return value;
            }

            private static async Task<int> Awaited(int[] numbers, int n)
            {
                var sum = 0;
                try
                {
                    foreach (var x in numbers)
                    {
                        if (x == n) { sum += await Later(100); break; }
                        if (x == 90) throw new FormatException();
                        if (x > 80) return sum;
                        foreach (var y in numbers)
                        {
                            if (y == n) break;
                            if (y == 90) goto after;
                            sum += y == 8 ? await Later(y) : 1;
                        }
                        sum += await Later(x);
                    }
                    sum *= 3;
                }
                finally { Closed += sum; }
                sum++;
                after: return sum;
            }

            private static async IAsyncEnumerable<int> StreamLater(int[] numbers, int n)
            {
                try
                {
                    foreach (var x in numbers)
                    {
                        if (x == n) { yield return await Later(100); break; }
                        if (x == 90) throw new FormatException();
                        if (x > 80) yield break;
                        yield return await Later(x);
                    }
                    yield return 7;
                }
                finally { Closed++; }
            }

            private static async Task<int> AwaitedStream(int[] numbers, int n)
            {
                var sum = 0;
                await foreach (var x in StreamLater(numbers, n)) { if (sum > 200) break; sum = sum * 3 + x; }
                return sum;
            }

            // Never complete when it is awaited: what follows runs from Finish.
            private sealed class Pause : INotifyCompletion
            {
                internal static readonly Queue<Action> Waiting = new();
                public bool IsCompleted => false;
                public Pause GetAwaiter() => this;
                public void GetResult() { }
                public void OnCompleted(Action continuation) => Waiting.Enqueue(continuation);
            }

            private static int Finish(Task<int> task)
            {
                while (Pause.Waiting.TryDequeue(out var next)) next();
                return task.GetAwaiter().GetResult();
            }

            public static int Run(int input)
            {
                var hash = 17;
                int[][] all = [[], [5, 3, 8], [1, 0, 2, 4], [4, 90, 1], [6, 85, 3], [8, 7, 3, 9, 2, 1, 5]];
                foreach (var numbers in all)
                {
                    for (var n = 0; n < 9; n++)
                    {
                        int result;
                        try
                        {
                            result = input switch
                            {
                                0 => Beside(numbers, n),
                                1 => Meeting(numbers, n),
                                2 => InATry(numbers, n),
                                3 => InACatch(numbers, n),
                                4 => InAFinally(numbers, n),
                                5 => LastInAFinally(numbers, n),
                                6 => InAFilter(numbers, n),
                                7 => First(numbers, n),
                                8 => OutOfTwo(numbers, n),
                                9 => TwoLoops(numbers, n),
                                10 => LoopAfterLoop(numbers, n),
                                11 => AroundATry(numbers, n),
                                12 => Iterated(numbers, n),
                                13 => Finish(Awaited(numbers, n)),
                                14 => Finish(AwaitedStream(numbers, n)),
                                _ => throw new NotSupportedException(),
                            };
                        }
                        catch (FormatException) { result = -9; }
                        catch (InvalidOperationException) { result = -10; }
                        catch (ArgumentException) { result = -11; }
                        hash = unchecked((hash * 31 + result) * 31 + Closed);
                    }
                }
                return hash;
            }

            public static int Trace() => 0;
        }
        """;
}
