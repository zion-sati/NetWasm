// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Control flow that enters a cycle at more than one block (#333): filtering iterators, gotos into a loop, a ring entered
// at three blocks, such a cycle inside a loop and inside a protected block, one too large to split, and a copied block
// that reads an array before the loop whose entry would have checked it. The optimizing presets copy the blocks one
// entry reaches so labels place the cycle; each program runs as desktop .NET does at every preset.
public sealed class IrreducibleCycleSplittingCompilationTests(CorrectnessTestRunner runner)
{
    public static TheoryData<string, FinalWasmOptimization> Cases
    {
        get
        {
            var data = new TheoryData<string, FinalWasmOptimization>();
            foreach (var name in Programs.Keys)
            {
                foreach (var optimization in new[]
                {
                    FinalWasmOptimization.None, FinalWasmOptimization.O0, FinalWasmOptimization.O1,
                    FinalWasmOptimization.O3, FinalWasmOptimization.Oz,
                })
                {
                    data.Add(name, optimization);
                }
            }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ACycleWithSeveralEntriesRunsAsDesktopDoes(string name, FinalWasmOptimization optimization) =>
        runner.Run(new("Irreducible" + name + optimization, "IrreducibleCycles", Prelude + Programs[name], [0, 1, 3, 7])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    private const string Prelude = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        namespace IrreducibleCycles;

        public static class Log { public static int Value; }

        public static partial class EntryPoint
        {
            public static int Trace() => 0;
        }

        """;

    private static readonly Dictionary<string, string> Programs = new()
    {
        // MoveNext resumes after the yield, at the increment, and starts at the loop's test.
        ["FilteringIterator"] = """
            public static partial class EntryPoint
            {
                static IEnumerable<int> Keep(int[] source, int mask)
                {
                    foreach (var x in source) if ((x & mask) == 0) yield return x;
                }

                public static int Run(int input)
                {
                    var data = new int[64];
                    for (var i = 0; i < data.Length; i++) data[i] = unchecked((int)((uint)(i + input) * 2654435761u >> 7));
                    var sum = 0;
                    var count = 0;
                    foreach (var x in Keep(data, 3)) { sum = unchecked(sum * 31 + x); count++; }
                    return sum ^ count;
                }
            }
            """,
        // Two yields in the loop: three entries, one of them after a nested condition.
        ["TwoYieldIterator"] = """
            public static partial class EntryPoint
            {
                static IEnumerable<int> Pairs(int n)
                {
                    for (var i = 0; i < n; i++)
                    {
                        if (i % 3 == 0) continue;
                        yield return i;
                        if (i % 2 == 0) yield return -i;
                    }
                }

                public static int Run(int input)
                {
                    var sum = 0;
                    foreach (var x in Pairs(input * 5 + 4)) sum = unchecked(sum * 7 + x);
                    return sum;
                }
            }
            """,
        // A filtering iterator over a list, whose enumerator a finally disposes: the cycle is in a protected block.
        ["ListFilteringIterator"] = """
            public static partial class EntryPoint
            {
                static IEnumerable<int> Odd(List<int> source)
                {
                    foreach (var x in source) if ((x & 1) == 1) yield return x * 3;
                }

                public static int Run(int input)
                {
                    var list = new List<int>();
                    for (var i = 0; i < 20 + input; i++) list.Add(i * i + input);
                    var sum = 0;
                    foreach (var x in Odd(list)) sum = unchecked(sum * 13 + x);
                    return sum;
                }
            }
            """,
        ["GotoIntoALoop"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Count(int start, bool skip)
                {
                    var i = start;
                    var n = 0;
                    if (skip) goto Increment;
                Test:
                    if (i >= 20) return n * 100 + i;
                    n += i & 3;
                Increment:
                    i += 2;
                    goto Test;
                }

                public static int Run(int input) => Count(input, input % 2 == 1) * 1000 + Count(input + 1, input % 2 == 0);
            }
            """,
        ["RingWithThreeEntries"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Ring(int input)
                {
                    var v = input;
                    var steps = 0;
                    switch (input % 3)
                    {
                        case 0: goto A;
                        case 1: goto B;
                        default: goto C;
                    }
                A:
                    v = unchecked(v * 3 + 1);
                    if (++steps > 12) goto Done;
                B:
                    v ^= v >> 2;
                    if (++steps > 12) goto Done;
                C:
                    v += 7;
                    if (++steps > 12) goto Done;
                    goto A;
                Done:
                    return v * 100 + steps;
                }

                public static int Run(int input) => Ring(input) ^ Ring(input + 1) ^ Ring(input + 2);
            }
            """,
        ["CycleInsideALoop"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Nested(int input)
                {
                    var total = 0;
                    for (var round = 0; round < 4; round++)
                    {
                        var i = round;
                        if (((round + input) & 1) == 0) goto Increment;
                    Test:
                        if (i >= 10) { total = total * 3 + i; continue; }
                        total += i;
                    Increment:
                        i += 3;
                        goto Test;
                    }
                    return total;
                }

                public static int Run(int input) => Nested(input);
            }
            """,
        ["CycleInsideATry"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Guarded(int input)
                {
                    var i = input;
                    var n = 0;
                    try
                    {
                        if ((input & 1) == 1) goto Increment;
                    Test:
                        if (i >= 30) return n;
                        n = n * 2 + i;
                    Increment:
                        i += 4;
                        goto Test;
                    }
                    finally
                    {
                        Log.Value++;
                    }
                }

                public static int Run(int input)
                {
                    Log.Value = 0;
                    return Guarded(input) * 10 + Log.Value;
                }
            }
            """,
        // Two branches from outside the cycle enter it at its increment, so the increment's copy is reached from both
        // and is placed under a label of its own. Release IL's two tests are pure, so the optimizing presets fuse them
        // into one branch first, and only Debug IL keeps both; CopyEnteredThroughACall keeps both in either.
        ["CopyEnteredByTwoBranches"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Count(int input)
                {
                    var i = input;
                    var n = 0;
                    if ((input & 1) == 1) goto Increment;
                    if ((input & 2) == 2) goto Increment;
                Test:
                    if (i >= 30) return n;
                    n = n * 2 + i;
                Increment:
                    i += 4;
                    goto Test;
                }

                public static int Run(int input) => Count(input) * 10 + Count(input + 2);
            }
            """,
        // The second test is a call, which no optimization fuses with the first, so Release IL too enters the
        // increment's copy from two branches.
        ["CopyEnteredThroughACall"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static bool SecondBitSet(int value) => (value & 2) == 2;

                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Count(int input)
                {
                    var i = input;
                    var n = 0;
                    if ((input & 1) == 1) goto Increment;
                    if (SecondBitSet(input)) goto Increment;
                Test:
                    if (i >= 30) return n;
                    n = n * 2 + i;
                Increment:
                    i += 4;
                    goto Test;
                }

                public static int Run(int input) => Count(input) * 10 + Count(input + 2);
            }
            """,
        ["CopyEnteredByTwoBranchesInsideATry"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Guarded(int input)
                {
                    var i = input;
                    var n = 0;
                    try
                    {
                        if ((input & 1) == 1) goto Increment;
                        if ((input & 2) == 2) goto Increment;
                    Test:
                        if (i >= 30) return n;
                        n = n * 2 + i;
                    Increment:
                        i += 4;
                        goto Test;
                    }
                    finally
                    {
                        Log.Value++;
                    }
                }

                public static int Run(int input)
                {
                    Log.Value = 0;
                    return Guarded(input) * 10 + Log.Value;
                }
            }
            """,
        // A branch from outside the cycle enters it at an inner loop, the cheaper part of the cycle to copy, so the
        // inner loop is copied whole. Its header branches to two blocks inside it, so the copy is a loop under a label
        // of its own.
        ["CopiedLoop"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Count(int input)
                {
                    var i = input & 7;
                    var n = input;
                    if ((input & 1) == 1) goto Inner;
                Test:
                    if (i >= 60) return n;
                    n = unchecked(n * 7 + i * 3 - (n >> 2) + (i ^ 5));
                    n = unchecked(n % 10007 + (n >> 3) - i);
                    n = unchecked((n ^ (n << 3)) % 9973 + i * i);
                Inner:
                    if ((i & 1) == 0) n += i; else n -= 1;
                    i++;
                    if ((i & 3) != 0) goto Inner;
                    goto Test;
                }

                public static int Run(int input) => unchecked(Count(input) * 10 + Count(input + 1));
            }
            """,
        ["CopiedLoopInsideATry"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Guarded(int input)
                {
                    var i = input & 7;
                    var n = input;
                    try
                    {
                        if ((input & 1) == 1) goto Inner;
                    Test:
                        if (i >= 60) return n;
                        n = unchecked(n * 7 + i * 3 - (n >> 2) + (i ^ 5));
                        n = unchecked(n % 10007 + (n >> 3) - i);
                        n = unchecked((n ^ (n << 3)) % 9973 + i * i);
                    Inner:
                        if ((i & 1) == 0) n += i; else n -= 1;
                        i++;
                        if ((i & 3) != 0) goto Inner;
                        goto Test;
                    }
                    finally
                    {
                        Log.Value++;
                    }
                }

                public static int Run(int input)
                {
                    Log.Value = 0;
                    return unchecked(Guarded(input) * 10 + Log.Value);
                }
            }
            """,
        // The method's first instruction heads a loop around the cycle, so the loop holds the method's entry, which is
        // its only entry. It takes no argument and keeps its state in static fields: an argument is copied to a local
        // ahead of the loop.
        ["LoopAtTheEntryAroundTheCycle"] = """
            public static partial class EntryPoint
            {
                static int Step;

                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Spin()
                {
                Top:
                    Log.Value = unchecked(Log.Value * 5 + Step);
                    if ((Log.Value & 4) == 4) goto Increment;
                Test:
                    if ((Log.Value & 48) == 48) return Log.Value;
                    Log.Value = unchecked(Log.Value + 9);
                Increment:
                    Log.Value = unchecked(Log.Value + 2);
                    if ((Log.Value & 3) == 0) goto Test;
                    if ((Log.Value & 1) == 1) goto Top;
                    return -Log.Value;
                }

                public static int Run(int input)
                {
                    Log.Value = 3;
                    Step = input;
                    return Spin();
                }
            }
            """,
        // The cycle lies in loops nested deeper than splitting looks, so it keeps its dispatcher.
        ["CycleNestedTooDeepToSplit"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Deep(int input)
                {
                    var n = input;
                    for (var l0 = 0; l0 < 1; l0++)
                    for (var l1 = 0; l1 < 1; l1++)
                    for (var l2 = 0; l2 < 1; l2++)
                    for (var l3 = 0; l3 < 1; l3++)
                    for (var l4 = 0; l4 < 1; l4++)
                    for (var l5 = 0; l5 < 1; l5++)
                    for (var l6 = 0; l6 < 1; l6++)
                    for (var l7 = 0; l7 < 1; l7++)
                    for (var l8 = 0; l8 < 1; l8++)
                    for (var l9 = 0; l9 < 1; l9++)
                    for (var l10 = 0; l10 < 1; l10++)
                    for (var l11 = 0; l11 < 1; l11++)
                    for (var l12 = 0; l12 < 1; l12++)
                    for (var l13 = 0; l13 < 1; l13++)
                    for (var l14 = 0; l14 < 1; l14++)
                    for (var l15 = 0; l15 < 1; l15++)
                    for (var l16 = 0; l16 < 1; l16++)
                    for (var l17 = 0; l17 < 1; l17++)
                    for (var l18 = 0; l18 < 1; l18++)
                    for (var l19 = 0; l19 < 1; l19++)
                    for (var l20 = 0; l20 < 1; l20++)
                    for (var l21 = 0; l21 < 1; l21++)
                    for (var l22 = 0; l22 < 1; l22++)
                    for (var l23 = 0; l23 < 1; l23++)
                    for (var l24 = 0; l24 < 1; l24++)
                    for (var l25 = 0; l25 < 1; l25++)
                    for (var l26 = 0; l26 < 1; l26++)
                    for (var l27 = 0; l27 < 1; l27++)
                    for (var l28 = 0; l28 < 1; l28++)
                    for (var l29 = 0; l29 < 1; l29++)
                    for (var l30 = 0; l30 < 1; l30++)
                    for (var l31 = 0; l31 < 1; l31++)
                    for (var l32 = 0; l32 < 1; l32++)
                    for (var l33 = 0; l33 < 1; l33++)
                    {
                        if ((n & 1) == 1) goto Increment;
                    Test:
                        if (n >= 40) goto Done;
                        n = n * 2 + 1;
                    Increment:
                        n += 3;
                        goto Test;
                    Done:
                        n++;
                    }
                    return n;
                }

                public static int Run(int input) => Deep(input);
            }
            """,
        // Array reads throughout a split cycle, which labels place (labeled loops and blocks), null arrays included,
        // entered at the copied inner loop and at the outer test.
        ["ArraysThroughASplitCycle"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Sum(int[] a, int input)
                {
                    var i = input & 3;
                    var n = 0;
                    if ((input & 1) == 1) goto Inner;
                Test:
                    if (i >= 24) return n;
                    switch (a[i & 7] & 3)
                    {
                        case 0: n += a[i & 7]; break;
                        case 1: n -= 1; break;
                        case 2: n ^= a[(i + 1) & 7]; break;
                        default: n += 7; break;
                    }
                Inner:
                    if ((a[i & 7] & 1) == 0) n += a[i & 7]; else n -= 1;
                    i++;
                    if ((i & 3) != 0) goto Inner;
                    goto Test;
                }

                static int Guarded(int[] a, int input)
                {
                    try { return Sum(a, input); } catch (NullReferenceException) { return -1; }
                }

                public static int Run(int input) => unchecked(
                    Guarded(input == 3 ? null! : new[] { 3, 8, 5, 2, 9, 4, 7, input }, input) * 1000 + Guarded(null!, input & 2));
            }
            """,
        // Each side of the cycle holds more code than splitting copies, so it keeps its dispatcher.
        ["CycleTooLargeToSplit"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int Large(int input)
                {
                    var v = input;
                    var steps = 0;
                    if ((input & 1) == 1) goto Second;
                First:
                    v = unchecked(v * 31 + 1); v = unchecked(v * 31 + 2); v = unchecked(v * 31 + 3); v = unchecked(v * 31 + 4);
                    v = unchecked(v * 31 + 5); v = unchecked(v * 31 + 6); v = unchecked(v * 31 + 7); v = unchecked(v * 31 + 8);
                    v = unchecked(v * 31 + 9); v = unchecked(v * 31 + 10); v = unchecked(v * 31 + 11); v = unchecked(v * 31 + 12);
                    if (++steps > 6) return v;
                Second:
                    v ^= v >> 1; v ^= v >> 2; v ^= v >> 3; v ^= v >> 4; v ^= v >> 5; v ^= v >> 6;
                    v ^= v << 1; v ^= v << 2; v ^= v << 3; v ^= v << 4; v ^= v << 5; v ^= v << 6;
                    v ^= v >> 7; v ^= v >> 8; v ^= v >> 9; v ^= v >> 10; v ^= v >> 11; v ^= v >> 12;
                    if (++steps > 6) return v;
                    goto First;
                }

                public static int Run(int input) => Large(input);
            }
            """,
        // The increment is copied before the loop for the goto; the loop's test would check the array for null on entry,
        // but the copy reads it first, and must throw there when it is null.
        ["CopiedArrayAccessBeforeTheLoop"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                static int SumFrom(int[] a, bool skip)
                {
                    var i = 0;
                    var sum = 0;
                    if (skip) goto Increment;
                Test:
                    if (i >= a.Length) return sum;
                    sum += a[i];
                Increment:
                    sum += a[0];
                    i++;
                    goto Test;
                }

                public static int Run(int input)
                {
                    var a = input == 3 ? null! : new[] { 1, 2, 3, input };
                    try
                    {
                        return SumFrom(a, input != 0);
                    }
                    catch (Exception e)
                    {
                        return e is NullReferenceException ? -1 : -2;
                    }
                }
            }
            """,
    };
}
