// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed class StaticInitializationHoistingCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class Table
        {
            public static int Count = 100;
            public static int Step = 2;
            public static readonly int[] Values = [1, 2, 3];
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var sum = 0;
                for (var i = 0; i < Table.Count; i++) sum += Table.Values[i % Table.Values.Length];
                return sum + Maybe(input) + Guarded(input) + AfterAThrowingRead(Table.Values);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AfterAThrowingRead(int[] values) => values.Length + Table.Count + Table.Step;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Maybe(int input) => input > 0 ? Table.Count : 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Guarded(int input)
            {
                try { return Table.Count; }
                catch (TypeInitializationException) { return -1; }
            }
        }
        """;

    // A loop over a BeforeFieldInit type's statics checked the type on every
    // access, and kept references in a root frame across the possible
    // initializer call. A method whose paths all reach the type with nothing
    // observable first checks it once, at entry, and its other accesses check
    // nothing; elsewhere an access an earlier one covers checks nothing.
    [Fact]
    public void O3ChecksABeforeFieldInitTypeOnceAtTheEntryOfAMethodThatAlwaysAccessesIt()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("StaticInitializationHoisting", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "EntryPoint",
            "Run",
            [],
            Optimization: FinalWasmOptimization.O3));
        CilMethodBody Body(string name) => compilation.Program.Methods.Values
            .Single(method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == name).Body;

        var run = Body("Run").Instructions;
        Assert.Equal([CilOperation.LoadStaticFieldAddress, CilOperation.Pop], run.Take(2).Select(i => i.Operation));
        // One entry check covers the type, so the loop's accesses are left as they were.
        Assert.Single(run, instruction => instruction.Operation == CilOperation.Pop &&
            run[run.IndexOf(instruction) - 1].Operation == CilOperation.LoadStaticFieldAddress);
        // An access on only some paths keeps its check there, and a method with
        // exception regions keeps its checks where they can be handled.
        Assert.NotEqual(CilOperation.LoadStaticFieldAddress, Body("Maybe").Instructions[0].Operation);
        Assert.NotEqual(CilOperation.LoadStaticFieldAddress, Body("Guarded").Instructions[0].Operation);
        // A read that may throw comes first, so the type checks at its first access, which covers the second.
        var afterARead = Body("AfterAThrowingRead");
        var accesses = afterARead.Instructions.Where(StaticFieldInitializationClassifier.IsStaticFieldAccess).ToArray();
        Assert.Equal([false, true], accesses.Select(access => afterARead.ArrayBoundsProof?.ProvesInitialized(access.Offset) == true));
        Assert.Equal(504, ExecuteWithNode(compilation.ApplicationModule, assets.Directory, 1));
    }

    // When each BeforeFieldInit type initializes against the code around its first access, as the digits its
    // initializer appends to Log.Value show; each input runs one scenario in a fresh process. A loop that runs no
    // iteration never initializes its type (1); an access after a side effect (2) or after a throw (3) initializes
    // after it, and an initializer that would throw never runs where an earlier throw leaves first (4); a loop whose
    // body has an effect before the access initializes after that effect (5) and one whose body has none, before the
    // effect that follows the loop (6); two types read in either order initialize in that order (7, 8). Desktop .NET
    // gives the same logs, tiered or fully optimized, and so does every level.
    private const string OrderSource = """
        using System;
        using System.Runtime.CompilerServices;

        public static class Log
        {
            public static int Value;

            public static int Add(int digit)
            {
                Value = Value * 10 + digit;
                return 5;
            }
        }

        public static class Unused { public static int F = Log.Add(9); }
        public static class Ordered { public static int F = Log.Add(2); }
        public static class Thrown { public static int F = Log.Add(4); }
        public static class Broken { public static int F = Fail(); private static int Fail() => throw new InvalidOperationException(); }
        public static class Effect { public static int F = Log.Add(6); }
        public static class Pure { public static int F = Log.Add(7); }
        public static class Left { public static int F = Log.Add(1); }
        public static class Right { public static int F = Log.Add(2); }
        public static class Counted { public static int F = Log.Add(3); }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ZeroTrip(int n)
            {
                var sum = 0;
                for (var i = 0; i < n; i++) sum += Unused.F;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AfterAnEffect(int x)
            {
                Log.Add(1);
                return Ordered.F + x;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AfterAThrow(int[]? values) => values!.Length + Thrown.F;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BeforeAFailingInitializer(int[]? values) => values!.Length + Broken.F;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EffectInTheLoop(int n)
            {
                var sum = 0;
                for (var i = 0; i < n; i++)
                {
                    Log.Add(5);
                    sum += Effect.F;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PureLoop(int n)
            {
                var sum = 0;
                for (var i = 0; i < n; i++) sum += Pure.F;
                Log.Add(1);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Arms(bool leftFirst) => leftFirst ? Left.F + Right.F : Right.F + Left.F;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IncrementingHeader(int n)
            {
                var sum = 0;
                var i = 0;
                while (i++ < n) sum += Counted.F;
                return sum + i;
            }

            public static int Run(int input)
            {
                var none = input > 100 ? new int[input] : null;
                var sum = 0;
                switch (input)
                {
                    case 1:
                        sum = ZeroTrip(input - 1);
                        Log.Add(1);
                        sum += Unused.F;
                        break;
                    case 2:
                        sum = AfterAnEffect(input);
                        break;
                    case 3:
                        try { sum = AfterAThrow(none); }
                        catch (NullReferenceException) { Log.Add(3); }
                        break;
                    case 4:
                        try { sum = BeforeAFailingInitializer(none); }
                        catch (NullReferenceException) { Log.Add(3); }
                        catch (TypeInitializationException) { Log.Add(8); }
                        break;
                    case 5:
                        sum = EffectInTheLoop(2);
                        break;
                    case 6:
                        sum = PureLoop(2);
                        break;
                    case 9:
                        sum = IncrementingHeader(2);
                        Log.Add(sum % 10);
                        break;
                    default:
                        sum = Arms(input == 7);
                        break;
                }
                return sum >= 0 ? Log.Value : -1;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void EachLevelInitializesWhereO0Does(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("StaticInitializationOrder", OrderSource);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: optimization));

        int[] expected = [19, 12, 3, 3, 565, 71, 12, 21, 33];
        Assert.Equal(expected, expected.Select((_, index) => ExecuteWithStandardWasiNode(compilation.ApplicationModule,
            assets.Directory, index + 1, target, compilation.StaticDataEnd)));
    }

    // Every caller passes SumAfterCall 64, so at Oz and O3 a whole-program reduction rewrites it after its optimization
    // (ConstantArgumentProgramReducer) and its proofs are planned again: the loop's read of Table still finds the check
    // placed ahead of the loop, as in a method no reduction rewrote, rather than checking on every iteration.
    [Theory]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ARewrittenBodyKeepsTheProofOfItsInitializedReads(FinalWasmOptimization optimization)
    {
        const string source = """
            using System.Runtime.CompilerServices;

            public static class Table
            {
                public static readonly int[] Values = Make();

                private static int[] Make()
                {
                    var values = new int[64];
                    for (var i = 0; i < values.Length; i++) values[i] = i;
                    return values;
                }
            }

            public static class Log
            {
                public static int Count;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static void Note() => Count++;
            }

            public static class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SumAfterCall(int n)
                {
                    Log.Note();
                    var sum = 0;
                    for (var i = 0; i < n; i++) sum += Table.Values[i & 63];
                    return sum;
                }

                public static int Run(int input) => SumAfterCall(64) + input + Log.Count;
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("StaticInitializationRewrittenBody", source);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimization));

        var body = compilation.Program.Methods.Values.Concat(compilation.Program.ConstructedMethods.Values)
            .Single(static method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "SumAfterCall").Body;
        var read = Assert.Single(body.Instructions, static instruction => instruction.Operation == CilOperation.LoadStaticField);
        Assert.DoesNotContain(body.Instructions, static instruction => instruction.Operation == CilOperation.LoadArgument);
        Assert.True(body.ArrayBoundsProof is { } proof && proof.Describes(body.Instructions, body.Locals, body.LocalSignatureTypes) &&
            proof.ProvesInitialized(read.Offset));
        Assert.Equal(2018, ExecuteWithStandardWasiNode(compilation.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
            compilation.StaticDataEnd));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, true, 1, 504)]
    [InlineData(WasmTarget.Wasm32, true, 0, 404)]
    [InlineData(WasmTarget.Wasm64, true, 1, 504)]
    [InlineData(WasmTarget.Wasm32, false, 1, 504)]
    public void HoistedChecksReadTheInitializedValues(WasmTarget target, bool optimize, int input, int expected)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        Assert.Equal(expected, executor.Execute(new CompilationScenario(
            $"StaticInitializationHoisting_{target}_{optimize}",
            Source,
            "EntryPoint",
            Optimize: optimize,
            target,
            input,
            [])));
    }
}
