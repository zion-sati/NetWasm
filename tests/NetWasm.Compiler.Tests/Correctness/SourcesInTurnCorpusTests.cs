// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Queries that go through several sources, one after the other, or that keep what they have seen, and loops of a method's own that do, against
// desktop .NET. Each source
// may get a loop of its own, so which source an element comes from, the order, an early end, an exception from the loop, from the source or from
// the comparer, and what is disposed when must stay. The sources are empty, short and long, and share values.
public sealed class SourcesInTurnCorpusTests(CorrectnessTestRunner runner)
{
    private const int Forms = 21;
    private const int Sizes = 6;

    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void SourcesInTurnMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("SourcesInTurn", "NetWasm.Correctness.SourcesInTurn", Source, [.. Enumerable.Range(0, Forms * Sizes)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            FeatureSwitches = s_switches,
        });

    // Each enumerator has a local of its own, so it goes: an array's, and the box of a list's.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, "new int[input]")]
    [InlineData(FinalWasmOptimization.O3, "new int[input]")]
    [InlineData(FinalWasmOptimization.O1, "new List<int>(input) { input, 7 }")]
    [InlineData(FinalWasmOptimization.O3, "new List<int>(input) { input, 7 }")]
    public void AUnionMakesNoEnumerator(FinalWasmOptimization optimization, string first)
    {
        var body = Summing(optimization, first + ".Union(new int[input + 1])");

        Assert.DoesNotContain(body.Instructions, static instruction => instruction.Operation == CilOperation.Box);
        Assert.DoesNotContain(body.Instructions, static instruction => instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value.DeclaringType: var type } } &&
            type.CanonicalName.Contains("Enumerator", StringComparison.Ordinal));
    }

    // An iterator over one source has one loop, whose step to the next element is not copied: it stays a loop over vectors.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    public void AnIteratorOverOneSourceIsAVectorLoop(FinalWasmOptimization optimization) =>
        Assert.Contains(Summing(optimization, "Odd(new int[input])").Instructions, static instruction => instruction.Operation == CilOperation.LoadVector128);

    private static CilMethodBody Summing(FinalWasmOptimization optimization, string values)
    {
        var source = $$"""
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.SummedSources;

            public static class EntryPoint
            {
                private static int s_closed;

                public static int Run(int input)
                {
                    var sum = 0;
                    foreach (var item in {{values}}) sum += item;
                    return sum + s_closed;
                }

                private static IEnumerable<int> Odd(int[] items)
                {
                    try
                    {
                        foreach (var item in items) if ((item & 1) != 0) yield return item;
                    }
                    finally
                    {
                        s_closed++;
                    }
                }
            }
            """;
        using var assets = TestAssets.Create();
        var program = NetWasmCompiler.Compile(new CompilerOptions(
            assets.CompileOptimizedSource("SummedSources" + optimization, source), [.. assets.Framework], "NetWasm.Correctness.SummedSources.EntryPoint", "Run", [],
            Optimization: optimization)
        {
            FeatureSwitches = s_switches,
        }).Program;
        return program.Methods.Values.Single(static method => method.Method.Definition.Name == "Run").Body;
    }

    // As the SDK sets them.
    private static readonly ImmutableDictionary<string, bool> s_switches =
        ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false);

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;

        namespace NetWasm.Correctness.SourcesInTurn;

        public static class EntryPoint
        {
            private static int s_hash;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_hash = 17;
                var (first, second) = (input / 21) switch { 0 => (0, 0), 1 => (0, 3), 2 => (1, 0), 3 => (5, 1), 4 => (2, 6), _ => (40, 70) };
                try
                {
                    Query(input % 21, Values(first, 3), Values(second, 5));
                }
                catch (Exception failure)
                {
                    Note(failure is InvalidOperationException ? 1001 : failure is ArgumentNullException ? 1002 : failure is NotSupportedException ? 1003 : 1004);
                }

                return s_hash;
            }

            private static void Note(int value) => s_hash = unchecked(s_hash * 31 + value);

            private static int[] Values(int count, int step)
            {
                var values = new int[count];
                for (var index = 0; index < count; index++) values[index] = index * step % 23 - 4;
                return values;
            }

            private static void Query(int form, int[] first, int[] second)
            {
                switch (form)
                {
                    case 0:
                        foreach (var item in first.Union(second)) Note(item);
                        break;
                    case 1:
                        foreach (var item in new List<int>(first).Union(second)) Note(item);
                        break;
                    case 2:
                        foreach (var item in new Logged(first, 100, -1).Union(new Logged(second, 200, -1)))
                        {
                            Note(item);
                            if (item == 1) break;
                        }

                        break;
                    case 3:
                        foreach (var item in new List<int>(first).Union(new List<int>(second), new Remainders(5, 99))) Note(item);
                        break;
                    case 4:
                        foreach (var item in first.Union(second).Union(new List<int> { 50, 1, 51 })) Note(item);
                        break;
                    case 5:
                        foreach (var item in first.Select(value => "a" + value).Union(second.Select(value => "a" + value))) Note(item.Length * 7 + item[^1]);
                        break;
                    case 6:
                        foreach (var item in first.Union(second))
                        {
                            Note(item);
                            if (item == 6) throw new NotSupportedException();
                        }

                        break;
                    case 7:
                        var changed = new List<int>(second);
                        foreach (var item in first.Union(changed))
                        {
                            Note(item);
                            if (item == 1) changed.Add(3);
                        }

                        break;
                    case 8:
                        foreach (var item in first.Union(first.Length == 1 ? null : second)) Note(item);
                        break;
                    case 9:
                        var twice = first.Union(second);
                        foreach (var item in twice) Note(item);
                        foreach (var item in twice) Note(item + 1);
                        break;
                    case 10:
                        var (odd, even, last) = (0, 0, 0);
                        foreach (var item in first.Union(second))
                        {
                            if ((item & 1) != 0) odd += item * 3;
                            else if (item > 4) even ^= item + last;
                            else for (var step = 0; step < 3; step++) even += step * item;
                            last = item;
                            Note(odd - even);
                        }

                        Note(last);
                        break;
                    case 11:
                        foreach (var item in first.Union(second))
                        {
                            try
                            {
                                if (item == 2) continue;
                                if (item == 11) break;
                                Note(item);
                            }
                            finally
                            {
                                Note(300);
                            }
                        }

                        break;
                    case 12:
                        foreach (var item in first.Concat(second).Concat(new List<int> { 60, 61 })) Note(item);
                        break;
                    case 13:
                        foreach (var item in first.Prepend(70).Append(71).Union(second.Append(72))) Note(item);
                        break;
                    case 14:
                        Note(InTurn(first, second));
                        break;
                    case 15:
                        Note(new HashSet<int>(first).Union(new Logged(second, 400, -1)).Sum());
                        break;
                    case 16:
                        foreach (var item in new Logged(first, 500, 3).Union(new Logged(second, 600, 4))) Note(item);
                        break;
                    case 17:
                        foreach (var item in new List<int>(first).DistinctBy(value => value == 14 ? throw new InvalidOperationException() : value % 9))
                        {
                            Note(item);
                            if (item == second.Length) break;
                        }

                        break;
                    case 18:
                        foreach (var (key, count) in new List<int>(second).CountBy(value => value & 3)) Note(key * 100 + count);
                        break;
                    case 19:
                        foreach (var item in new List<int>(first).GroupJoin(new List<int>(second), value => value & 7, value => value & 7, (value, others) => value * 10 + others.Count())) Note(item);
                        break;
                    default:
                        foreach (var item in first.Union(second, new Remainders(7, 8))) Note(item);
                        break;
                }
            }

            // The first element of a source is looked for apart from the rest.
            private static int InTurn(int[] first, int[] second)
            {
                var (state, index, sum) = (0, 0, 0);
                var values = first;
                while (true)
                {
                    if (state == 0)
                    {
                        while (true)
                        {
                            index = 0;
                            state++;
                            if (index < values.Length) break;
                            if (state != 1) return sum;
                            values = second;
                        }
                    }
                    else
                    {
                        while (true)
                        {
                            index++;
                            if (index < values.Length) break;
                            if (state != 1) return sum;
                            values = second;
                            index = -1;
                            state++;
                        }
                    }

                    sum = unchecked(sum * 5 + values[index] + state);
                }
            }

            private sealed class Remainders(int divisor, int refused) : IEqualityComparer<int>
            {
                public bool Equals(int left, int right) => left % divisor == right % divisor;

                public int GetHashCode(int value) => value == refused ? throw new NotSupportedException() : value % divisor;
            }

            // Notes each step, and throws ahead of the element at the place given.
            private sealed class Logged(int[] values, int name, int failing) : IEnumerable<int>
            {
                public IEnumerator<int> GetEnumerator()
                {
                    Note(name);
                    try
                    {
                        for (var index = 0; index < values.Length; index++)
                        {
                            if (index == failing) throw new NotSupportedException();
                            Note(name + 1);
                            yield return values[index];
                        }
                    }
                    finally
                    {
                        Note(name + 2);
                    }
                }

                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }
        }
        """;
}
