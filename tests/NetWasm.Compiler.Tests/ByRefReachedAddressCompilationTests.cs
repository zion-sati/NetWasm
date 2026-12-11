// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Unrolled accesses through Unsafe.Add(ref first, i + k), where one access that reached its address proves the ones up to
// 64 KiB above it non-null: each still throws NullReferenceException exactly where its address is 0 (Mono AOT's rule:
// null plus a non-zero offset reads memory). Reads that go down keep their checks, as do reads after the base or the
// index changes to a value the proof does not follow, after a step back of the index, and after a join one of whose
// paths read nothing.
public sealed class ByRefReachedAddressCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class Probes
        {
            public static int Reads;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Fill(ref short first, nint start, short value)
            {
                Unsafe.Add(ref first, start) = value;
                Unsafe.Add(ref first, start + 1) = value;
                Unsafe.Add(ref first, start + 2) = value;
                Unsafe.Add(ref first, start + 3) = value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Up(ref short first, nint start)
            {
                Reads = 0;
                int total = Unsafe.Add(ref first, start); Reads++;
                total += Unsafe.Add(ref first, start + 1); Reads++;
                total += Unsafe.Add(ref first, start + 2); Reads++;
                total += Unsafe.Add(ref first, start + 3); Reads++;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Down(ref short first, nint start)
            {
                Reads = 0;
                int total = Unsafe.Add(ref first, start + 3); Reads++;
                total += Unsafe.Add(ref first, start + 2); Reads++;
                total += Unsafe.Add(ref first, start + 1); Reads++;
                total += Unsafe.Add(ref first, start); Reads++;
                return total;
            }

            // Fill's tail: groups of four, two and one, the index stepped between them.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Stepped(ref short first, nint start)
            {
                nint i = start;
                int total = Unsafe.Add(ref first, i) + Unsafe.Add(ref first, i + 1) + Unsafe.Add(ref first, i + 2) +
                    Unsafe.Add(ref first, i + 3);
                i += 4;
                total += Unsafe.Add(ref first, i) + Unsafe.Add(ref first, i + 1);
                i += 2;
                return total + Unsafe.Add(ref first, i);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int SteppedBack(ref short first, nint start)
            {
                nint i = start;
                int total = Unsafe.Add(ref first, i + 1);
                i -= 1;
                return total + Unsafe.Add(ref first, i);
            }

            // IndexOf's probes, each in the block the previous one's miss enters.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Find(ref short first, nint start, short value)
            {
                if (Unsafe.Add(ref first, start) == value) return 0;
                if (Unsafe.Add(ref first, start + 1) == value) return 1;
                if (Unsafe.Add(ref first, start + 2) == value) return 2;
                if (Unsafe.Add(ref first, start + 3) == value) return 3;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Rebased(ref short first, ref short other)
            {
                int total = first;
                first = ref other;
                return total + Unsafe.Add(ref first, 1);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Reindexed(ref short first, nint start, nint next)
            {
                nint i = start;
                int total = Unsafe.Add(ref first, i);
                i = next;
                return total + Unsafe.Add(ref first, i + 1);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static short Read(ref short at) => at;

            // Once Read is inlined its value is dropped (ldind; pop), but the read stays: it is what shows the store's
            // address is not 0. (C# alone writes no such read: Roslyn compiles `_ = Unsafe.Add(...)` and an unused
            // local to the call and a pop, never dereferencing the reference.)
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Discarded(ref short first, nint start)
            {
                Read(ref Unsafe.Add(ref first, start));
                Unsafe.Add(ref first, start + 1) = 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Joined(ref short first, nint start, bool read)
            {
                int total = 0;
                if (read) total = Unsafe.Add(ref first, start);
                return total + Unsafe.Add(ref first, start + 1);
            }
        }

        public static class EntryPoint
        {
            private static int Caught(Func<int> run)
            {
                try
                {
                    return run();
                }
                catch (NullReferenceException)
                {
                    return -1000;
                }
            }

            public static int Run(int input)
            {
                var values = new short[] { 1, 2, 3, 4, 5, 6, 7, 8 };
                ref var first = ref values[0];
                Probes.Fill(ref first, 2, (short)input);
                if (values[1] != 2 || values[2] != 42 || values[5] != 42 || values[6] != 7) return 1;
                if (Caught(() => { Probes.Fill(ref Unsafe.NullRef<short>(), 0, 9); return 0; }) != -1000) return 2;
                values = new short[] { 1, 2, 3, 4, 5, 6, 7, 8 };
                first = ref values[0];
                if (Probes.Up(ref first, 1) != 2 + 3 + 4 + 5) return 3;
                if (Caught(() => Probes.Up(ref Unsafe.NullRef<short>(), 0)) != -1000 || Probes.Reads != 0) return 4;
                if (Probes.Down(ref first, 1) != 2 + 3 + 4 + 5) return 5;
                if (Caught(() => Probes.Down(ref Unsafe.NullRef<short>(), 0)) != -1000 || Probes.Reads != 3) return 6;
                if (Probes.Stepped(ref first, 0) != 1 + 2 + 3 + 4 + 5 + 6 + 7) return 7;
                if (Caught(() => Probes.Stepped(ref Unsafe.NullRef<short>(), 0)) != -1000) return 8;
                if (Probes.SteppedBack(ref first, 3) != 5 + 3) return 9;
                if (Caught(() => Probes.SteppedBack(ref Unsafe.NullRef<short>(), 1)) != -1000) return 10;
                if (Probes.Find(ref first, 2, 5) != 2 || Probes.Find(ref first, 0, 42) != -1) return 11;
                if (Caught(() => Probes.Find(ref Unsafe.NullRef<short>(), 0, 1)) != -1000) return 12;
                if (Probes.Rebased(ref first, ref values[4]) != 1 + 6) return 13;
                if (Caught(() => Probes.Rebased(ref values[0], ref Unsafe.Subtract(ref Unsafe.NullRef<short>(), 1))) != -1000) return 14;
                if (Probes.Reindexed(ref first, 1, 4) != 2 + 6) return 15;
                if (Caught(() => Probes.Reindexed(ref Unsafe.NullRef<short>(), 1, -1)) != -1000) return 16;
                // The flag comes from the input, so the compiler cannot specialize Joined into a copy for each value.
                if (Probes.Joined(ref first, 2, input > 0) != 3 + 4 || Probes.Joined(ref first, 2, input < 0) != 4) return 17;
                if (Caught(() => Probes.Joined(ref Unsafe.NullRef<short>(), -1, input < 0)) != -1000) return 18;
                Probes.Discarded(ref first, 6);
                if (values[7] != 7 || values[6] != 7) return 19;
                if (Caught(() => { Probes.Discarded(ref Unsafe.NullRef<short>(), 0); return 0; }) != -1000) return 20;
                return 42;
            }
        }
        """;

    // The checks each probe keeps: one access proves the addresses above it, so Fill, Up, Stepped, Find and Discarded keep
    // only their first; Down's reads go down and keep all four; a step back, a new base or index, and a join keep a second.
    private static readonly (string Probe, int Checks)[] Checks =
    [
        ("Fill", 1), ("Up", 1), ("Down", 4), ("Stepped", 1), ("SteppedBack", 2), ("Find", 1), ("Rebased", 2), ("Reindexed", 2),
        ("Joined", 2), ("Discarded", 1),
    ];

    [Theory]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void AnAccessKeepsTheChecksOfTheAddressesAboveIt(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ByRefReachedAddressChecks_{optimization}_{target}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        var functions = Regex.Split(printed.StandardOutput, @"\n\s*\(func ")
            .Skip(1)
            .ToDictionary(static function => function[..function.IndexOfAny([' ', '\n'])], StringComparer.Ordinal);

        var found = Checks.Select(probe => (probe.Probe, NullCheck().Count(Function(probe.Probe)))).ToArray();
        Assert.Equal(Checks, found);
        Assert.Contains("load16_s", Function("Discarded"), StringComparison.Ordinal);

        string Function(string probe) => functions.TryGetValue($"$Probes::{probe}", out var text) ? text
            : throw new KeyNotFoundException($"no {probe} among {string.Join(", ", functions.Keys.Where(static name =>
                name.Contains("Probes", StringComparison.Ordinal)))}");
    }

    private static Regex NullCheck() => new(
        @"i(32|64)\.eqz\s+if ;; label = @\d+\s+i(32|64)\.const 1\s+call \$managed\.throw\s+unreachable\s+end");

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void NullAddressesThrowWhereTheirAddressIsZero(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ByRefReachedAddresses", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
    }
}
