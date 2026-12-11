// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Three-way comparisons inlined into tests of their result: Int32, UInt32 and Int64 CompareTo, a ternary, early
// returns, constants at the ends of the int32 range, and Comparer<int>.Default, each tested against zero by every
// relation, signed and unsigned, against other constants, and through an inlined `bool Less(...)`; inside try, catch
// and finally; an inlined `||` tested right before a try in a loop, whose filtered catch retries, as Socket.Connect
// does; and the span and array sorts that compare through them. Every result matches desktop on every profile and
// target.
public sealed class BranchValueThreadingCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.BranchThreading;

        public interface IThreeWay
        {
            int Compare(int a, int b);
        }

        public struct IntCompareTo : IThreeWay
        {
            public int Compare(int a, int b) => a.CompareTo(b);
        }

        public struct UIntCompareTo : IThreeWay
        {
            public int Compare(int a, int b) => ((uint)a).CompareTo((uint)b);
        }

        public struct LongCompareTo : IThreeWay
        {
            public int Compare(int a, int b) => ((long)a * 3).CompareTo((long)b * 3);
        }

        public struct Ternary : IThreeWay
        {
            public int Compare(int a, int b) => a < b ? -1 : a > b ? 1 : 0;
        }

        public struct Returns : IThreeWay
        {
            public int Compare(int a, int b)
            {
                if (a < b) return -1;
                if (a > b) return 1;
                return 0;
            }
        }

        public struct Wide : IThreeWay
        {
            public int Compare(int a, int b) => a < b ? int.MinValue : a > b ? int.MaxValue : 0;
        }

        public struct DefaultComparer : IThreeWay
        {
            public int Compare(int a, int b) => Comparer<int>.Default.Compare(a, b);
        }

        public struct TernaryComparer : IComparer<int>
        {
            public int Compare(int a, int b) => a < b ? -1 : a > b ? 1 : 0;
        }

        public struct CompareToComparer : IComparer<int>
        {
            public int Compare(int a, int b) => a.CompareTo(b);
        }

        public struct Descending : IComparer<int>
        {
            public int Compare(int a, int b) => b.CompareTo(a);
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                int[] values = [int.MinValue, -2, -1, 0, 1, 2, int.MaxValue];
                var hash = 17;
                foreach (var a in values)
                {
                    foreach (var b in values)
                    {
                        hash = Mix(hash, input switch
                        {
                            0 => Relations<IntCompareTo>(a, b),
                            1 => Relations<UIntCompareTo>(a, b),
                            2 => Relations<LongCompareTo>(a, b),
                            3 => Relations<Ternary>(a, b),
                            4 => Relations<Returns>(a, b),
                            5 => Relations<Wide>(a, b),
                            6 => Relations<DefaultComparer>(a, b),
                            7 => Guarded<Ternary>(a, b) + Guarded<IntCompareTo>(a, b) * 64,
                            8 => Sorted(a, b),
                            9 => Attempted(a, b),
                            _ => throw new ArgumentOutOfRangeException(nameof(input)),
                        });
                    }
                }
                return hash;
            }

            // Each test calls in its arm, so it stays a branch.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Relations<T>(int a, int b) where T : struct, IThreeWay
            {
                var compare = default(T);
                var bits = 0;
                if (compare.Compare(a, b) < 0) bits |= Bit(1);
                if (compare.Compare(a, b) <= 0) bits |= Bit(2);
                if (compare.Compare(a, b) == 0) bits |= Bit(4);
                if (compare.Compare(a, b) != 0) bits |= Bit(8);
                if (compare.Compare(a, b) > 0) bits |= Bit(16);
                if (compare.Compare(a, b) >= 0) bits |= Bit(32);
                if ((uint)compare.Compare(a, b) < 2u) bits |= Bit(64);
                if ((uint)compare.Compare(a, b) > 1u) bits |= Bit(128);
                if (compare.Compare(a, b) == 1) bits |= Bit(256);
                if (compare.Compare(a, b) < -1) bits |= Bit(512);
                if (Less(compare, a, b)) bits |= Bit(1024);
                if (!Less(compare, b, a)) bits |= Bit(2048);
                return bits;
            }

            private static bool Less<T>(T compare, int a, int b) where T : struct, IThreeWay => compare.Compare(a, b) < 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Guarded<T>(int a, int b) where T : struct, IThreeWay
            {
                var bits = 0;
                try
                {
                    if (default(T).Compare(a, b) < 0) bits |= Bit(1);
                    if (default(T).Compare(a, b) >= 0) throw new InvalidOperationException();
                }
                catch (InvalidOperationException)
                {
                    if (default(T).Compare(a, b) > 0) bits |= Bit(2);
                }
                finally
                {
                    if (default(T).Compare(a, b) <= 0) bits |= Bit(4);
                }
                if (default(T).Compare(a, b) != 0) bits |= Bit(8);
                return bits;
            }

            // The constant 1 the `||` leaves when its first operand holds is never sent past the test into the try.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Attempted(int a, int b)
            {
                var bits = 0;
                int[] tries = [a, b, a ^ b];
                foreach (var value in tries)
                {
                    if (Either(value, b))
                    {
                        try
                        {
                            bits = bits * 3 + Attempt(value);
                            break;
                        }
                        catch (InvalidOperationException exception) when (exception.Message.Length > 0 && value != int.MinValue)
                        {
                            bits += 5;
                        }
                    }
                }
                return bits;
            }

            private static bool Either(int a, int b) => a == b || (a > 0 && b < 0);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Attempt(int value) => value % 3 == 0 ? throw new InvalidOperationException("retry") : value & 7;

            private static int Sorted(int a, int b)
            {
                int[] data = [a, b, 3, -a, b ^ 0x5555, a / 3, 0, b - 1, a, 7, int.MaxValue, b];
                var hash = 0;
                var ternary = data.AsSpan().ToArray();
                ternary.AsSpan().Sort(new TernaryComparer());
                hash = Fold(hash, ternary);
                var compareTo = data.AsSpan().ToArray();
                compareTo.AsSpan().Sort(new CompareToComparer());
                hash = Fold(hash, compareTo);
                var descending = data.AsSpan().ToArray();
                descending.AsSpan().Sort(new Descending());
                hash = Fold(hash, descending);
                var comparison = data.AsSpan().ToArray();
                comparison.AsSpan().Sort(static (x, y) => x.CompareTo(y));
                hash = Fold(hash, comparison);
                var plain = data.AsSpan().ToArray();
                Array.Sort(plain);
                return Fold(hash, plain);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Bit(int value) => value;

            private static int Fold(int hash, int[] values)
            {
                foreach (var value in values) hash = Mix(hash, value);
                return hash;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    [Fact]
    public void ThreeWayComparisonsTestedByTheirCallersMatchDesktopAcrossCompilerProfilesAndTargets() =>
        runner.Run(new(
            "BranchValueThreadingCorpus",
            "NetWasm.Correctness.BranchThreading",
            Source,
            [.. Enumerable.Range(0, 10)])
        {
            Optimization = FinalWasmOptimization.O3,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    // At O3 the ternary's selects are gone from its caller's tests, and stay when the rule is off.
    [Fact]
    public void TheTernarysSelectsGoFromItsCallersTestsAtO3()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("BranchThreading", Source);

        var threaded = Compile(assets, assembly, null);
        var kept = Compile(assets, assembly,
            new WasmOptimizationOverrides(RangeBranchFolding: ManagedRangeBranchFolding.Disabled));

        Assert.Equal(0, Selects(threaded, "Relations"));
        Assert.True(Selects(kept, "Relations") > 0);
        foreach (var input in Enumerable.Range(0, 9))
        {
            Assert.Equal(
                CompilerTestSupport.ExecuteWithStandardWasiNode(kept.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, kept.StaticDataEnd),
                CompilerTestSupport.ExecuteWithStandardWasiNode(threaded.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, threaded.StaticDataEnd));
        }
    }

    // Every level that threads compiles the corpus, including a test right before a try (Attempted): the validator
    // rejects a branch into a try, which threading the `||`'s constant past that test made at O2.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void EveryLevelCompilesTheCorpus(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("BranchThreading", Source);

        var result = Compile(assets, assembly, null, optimization);

        Assert.Contains(result.Program.Methods.Values, static method => method.Method.Definition.Name == "Attempted");
    }

    private static int Selects(CompilationResult result, string name) =>
        result.Program.ConstructedMethods.Values
            .Where(method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.BranchThreading.EntryPoint" &&
                method.Method.Definition.Name == name &&
                method.Method.MethodArguments.Single().FullName == "NetWasm.Correctness.BranchThreading.Ternary")
            .Sum(static method => method.Body.Instructions.Count(static instruction => instruction.Operation == CilOperation.Select));

    private static CompilationResult Compile(
        TestAssets assets,
        string assembly,
        WasmOptimizationOverrides? overrides,
        FinalWasmOptimization optimization = FinalWasmOptimization.O3) =>
        NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.BranchThreading.EntryPoint", "Run", [],
            Optimization: optimization, OptimizationOverrides: overrides));
}
