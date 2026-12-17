// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Programs for three constant-flow rules, run against desktop at each preset: an argument followed across blocks
// where a starg writes it (on a path with no starg it holds what it was passed, which nothing knows), fields whose only
// stores put back their default (a store a join reaches, or one through an address, still writes), and a br carrying a
// constant into a branch that other paths reach with a value only known at run time.
public sealed class ConstantFlowRulesCompilationTests(CorrectnessTestRunner runner)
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
                    FinalWasmOptimization.None, FinalWasmOptimization.O1, FinalWasmOptimization.O3,
                    FinalWasmOptimization.Os, FinalWasmOptimization.Oz,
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
    public void RunsAsDesktopDoesAtEveryPreset(string name, FinalWasmOptimization optimization) =>
        runner.Run(new("ConstantFlow" + name + optimization, "ConstantFlowRules", Prelude + Programs[name], [0, 3, 7])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    private const string Prelude = """
        using System;
        using System.Runtime.CompilerServices;
        namespace ConstantFlowRules;

        public static partial class EntryPoint
        {
            public static int Trace() => 0;
        }

        """;

    private static readonly Dictionary<string, string> Programs = new()
    {
        // x is written on one path only: where reset is false it holds the caller's value. A call with constant
        // arguments may run a copy that stores them first, where the flow knows x.
        ["ReassignedArgument"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Pick(int x, bool reset)
                {
                    if (reset) x = 0;
                    if (x == 0) return 1;
                    return x + 10;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Count(int x, int limit)
                {
                    var total = 0;
                    while (x < limit) { total += x; x += 2; }
                    return x == limit ? total : -total;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static string Name(string? name, bool fallback)
                {
                    if (fallback && name == null) name = "none";
                    return name ?? "null";
                }

                public static int Run(int input)
                {
                    var total = Pick(input, input > 5) * 1000 + Pick(5, false) * 100 + Pick(5, true) * 10 + Pick(0, false);
                    total += Count(input, 9) + Count(1, 8) * 3;
                    total += Name(null, input > 2).Length * 7 + Name(null, false).Length + Name("abc", true).Length;
                    return total;
                }
            }
            """,
        // Pending, Cached and Zeroed are only ever reset. Count is reset and also written through its address, Level
        // and Set are reset and also stored a value, and Mixed's one store takes a 0 or the input from a join.
        ["DefaultStores"] = """
            public sealed class Flags
            {
                public bool Pending;
                public object? Cached;
                public int Count;
                public int Level;
                public int Mixed;

                public void Reset()
                {
                    Pending = false;
                    Cached = null;
                    Count = 0;
                    Level = 0;
                }
            }

            public static class Shared
            {
                public static int Zeroed;
                public static int Set;

                public static void Clear()
                {
                    Zeroed = 0;
                    Set = 0;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static void Arm(int value) => Set = value;
            }

            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Bump(ref int value) => value += 3;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Flags Make(int input)
                {
                    var flags = new Flags();
                    if (input > 1) flags.Level = input;
                    flags.Mixed = input > 4 ? 0 : input;
                    return flags;
                }

                public static int Run(int input)
                {
                    var flags = Make(input);
                    if (input > 5) flags.Reset();
                    var result = 0;
                    if (flags.Pending) result += 1;
                    if (flags.Cached != null) result += 2;
                    Bump(ref flags.Count);
                    if (flags.Count != 0) result += 4 * flags.Count;
                    if (flags.Level != 0) result += 100 * flags.Level;
                    if (flags.Mixed != 0) result += 5000 * flags.Mixed;
                    Shared.Clear();
                    if (Shared.Zeroed != 0) result += 1000;
                    if (input > 2) Shared.Arm(input);
                    if (Shared.Set != 0) result += 100000 * Shared.Set;
                    return result;
                }
            }
            """,
        // Inlined, each helper's constant result reaches the caller's test through a join that its other path reaches
        // with a call's result; s_never is never written, so its loads fold to false.
        ["ConstantIntoSharedBranch"] = """
            public static partial class EntryPoint
            {
            #pragma warning disable CS0649
                private static bool s_never;
            #pragma warning restore CS0649

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool Even(int value) => (value & 1) == 0;

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static bool Small(int i) => i < 2 || Even(i);

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static bool EvenOrNever(int i) => Even(i) || s_never;

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static bool NeverOrEven(int i) => s_never || Even(i);

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static bool ByThirds(int i) => i % 3 == 0 ? true : i % 3 == 1 ? false : Even(i);

                public static int Run(int input)
                {
                    var total = 0;
                    for (var i = 0; i < input + 3; i++)
                    {
                        if (Small(i)) total += 10; else total += 1;
                        if (EvenOrNever(i + input)) total += 100;
                        if (i > 1 && NeverOrEven(i)) total += 1000;
                        if (ByThirds(i)) total += 10000; else total -= 3;
                        if (!Small(i + 1)) total += 7;
                    }
                    return total;
                }
            }
            """,
    };
}
