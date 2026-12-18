// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// More shapes of a nested try whose leave runs past the next try in its scope, inside an async method's try whose
// finally awaits (LeaveToLoopConditionPastNextTryCompilationTests has the first ones): a leave past two trys, a leave to
// the next try's own entry (a do-while loop), a catch's goto past the loop to code after it, the shape one try deeper,
// a first try that awaits itself, a loop try with a filtered catch and a finally, and a catch that breaks out of a for
// loop. Each runs as an asynchronous Main at every level from Debug and Release IL, and its result, finally count and
// catch count, folded into an exit code, must be what desktop .NET computes from either.
public sealed class LeavePastNextTryShapesCompilationTests
{
    private const string Source = """
        using System;
        using System.Threading.Tasks;

        namespace LeavePastNextTryShapes;

        public static class EntryPoint
        {
            public const int ShapeCount = 9;

            private static Task<int>? s_pending;
            private static int s_finally;
            private static int s_caught;

            public static int Run(int input)
            {
                s_finally = 0;
                s_caught = 0;
                // Never true, but unknown to the compiler: the first trys can throw at every level.
                var fail = input < 0;
                s_pending = input switch
                {
                    0 => PastTwoTrys(3, 1, fail),
                    1 => ToTheNextTrysEntry(3, 1, fail),
                    2 => PastTheLoop(3, true),
                    3 => PastTheLoop(3, false),
                    4 => OneLevelDeeper(3, 0, fail),
                    5 => FirstTryAwaits(2),
                    6 => FinallyInTheLoop(4, 2, fail),
                    7 => BreakFromTheLoop(4, 2, fail),
                    _ => PastTwoTrys(0, -1, fail),
                };
                return input + 1;
            }

            // The result, the finallys' and the catches' counts, folded under 128 for an exit code.
            public static int Observe() =>
                s_pending is not { IsCompleted: true } pending ? 126
                : pending.IsFaulted || pending.IsCanceled ? 127
                : (pending.Result * 7 + s_finally * 3 + s_caught) & 0x7f;

            private static async Task Step(int iteration, int throwAt)
            {
                await Task.Yield();
                if (iteration == throwAt) throw new InvalidOperationException();
            }

            private static async Task<int> Check(int value)
            {
                await Task.Yield();
                return value;
            }

            private static int Prepare(bool fail) => fail ? throw new FormatException() : 1;

            private sealed class Scope : IDisposable
            {
                public void Dispose() => s_caught += 2;
            }

            // The first try's leave to the loop condition passes two trys, both in the loop.
            private static async Task<int> PastTwoTrys(int count, int throwAt, bool failFirst)
            {
                var total = 0;
                try
                {
                    try { total += Prepare(failFirst); } catch (FormatException) { s_caught++; }
                    while (count > 0)
                    {
                        count--;
                        try { await Step(count, throwAt); }
                        catch (InvalidOperationException) { s_caught++; continue; }
                        try { await Step(count, -1); total += 1; }
                        catch (InvalidOperationException) { s_caught += 10; continue; }
                        total += 2;
                    }
                }
                finally
                {
                    await Task.Yield();
                    s_finally++;
                }
                return total;
            }

            // A do-while loop: the first try leaves to the loop's first block, where the loop's own try begins.
            private static async Task<int> ToTheNextTrysEntry(int count, int throwAt, bool failFirst)
            {
                var total = 0;
                try
                {
                    try { total += Prepare(failFirst); } catch (FormatException) { s_caught++; }
                    do
                    {
                        try { await Step(count, throwAt); }
                        catch (InvalidOperationException) { s_caught++; continue; }
                        total += 2;
                    }
                    while (--count > 0);
                }
                finally
                {
                    await Task.Yield();
                    s_finally++;
                }
                return total;
            }

            // The first try's catch leaves past the loop and its try, to code after the loop.
            private static async Task<int> PastTheLoop(int count, bool fail)
            {
                var total = 0;
                try
                {
                    try { total += Prepare(fail); }
                    catch (FormatException) { s_caught++; goto Done; }
                    while (count > 0)
                    {
                        count--;
                        try { await Step(count, -1); }
                        catch (InvalidOperationException) { s_caught++; continue; }
                        total += 2;
                    }
                Done:
                    total += 10;
                }
                finally
                {
                    await Task.Yield();
                    s_finally++;
                }
                return total;
            }

            // The shape one try deeper: the trys are children of a try that is itself a child of the outer one.
            private static async Task<int> OneLevelDeeper(int count, int throwAt, bool failFirst)
            {
                var total = 0;
                try
                {
                    try
                    {
                        try { total += Prepare(failFirst); } catch (FormatException) { s_caught++; }
                        while (count > 0)
                        {
                            count--;
                            try { await Step(count, throwAt); }
                            catch (InvalidOperationException) { s_caught++; continue; }
                            total += 2;
                        }
                    }
                    finally
                    {
                        await Task.Yield();
                        s_finally++;
                    }
                }
                finally
                {
                    await Task.Yield();
                    s_finally += 2;
                }
                return total;
            }

            // The first try awaits too: a using whose body awaits, then the loop.
            private static async Task<int> FirstTryAwaits(int count)
            {
                var total = 0;
                try
                {
                    using (new Scope()) { total += await Check(5); }
                    while (count > 0)
                    {
                        count--;
                        try { await Step(count, -1); }
                        catch (InvalidOperationException) { s_caught++; continue; }
                        total += 2;
                    }
                }
                finally
                {
                    await Task.Yield();
                    s_finally++;
                }
                return total;
            }

            // The loop's try has a filtered catch and a finally.
            private static async Task<int> FinallyInTheLoop(int count, int throwAt, bool failFirst)
            {
                var total = 0;
                try
                {
                    try { total += Prepare(failFirst); } catch (FormatException) { s_caught++; }
                    while (count > 0)
                    {
                        count--;
                        try { await Step(count, throwAt); }
                        catch (InvalidOperationException) when (count % 2 == 0) { s_caught++; continue; }
                        finally { s_finally++; }
                        total += 2;
                    }
                }
                finally
                {
                    await Task.Yield();
                    s_finally++;
                }
                return total;
            }

            // A for loop whose catch breaks out of it.
            private static async Task<int> BreakFromTheLoop(int count, int throwAt, bool failFirst)
            {
                var total = 0;
                try
                {
                    try { total += Prepare(failFirst); } catch (FormatException) { s_caught++; }
                    for (var index = 0; index < count; index++)
                    {
                        try { await Step(index, throwAt); }
                        catch (InvalidOperationException) { s_caught++; break; }
                        total += 3;
                    }
                }
                finally
                {
                    await Task.Yield();
                    s_finally++;
                }
                return total;
            }
        }
        """;

    public static TheoryData<FinalWasmOptimization, WasmTarget, bool> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, WasmTarget, bool>();
        foreach (var level in new[]
                 {
                     FinalWasmOptimization.None, FinalWasmOptimization.O0, FinalWasmOptimization.O1,
                     FinalWasmOptimization.Oz, FinalWasmOptimization.O3,
                 })
        {
            foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            {
                cases.Add(level, target, true);
                cases.Add(level, target, false);
            }
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EveryShapeComputesWhatDesktopComputes(
        FinalWasmOptimization optimization,
        WasmTarget target,
        bool optimizedIl)
    {
        using var assets = TestAssets.Create();
        var (source, entryType) = AsyncObservationEntry.Append(
            Source, "LeavePastNextTryShapes.EntryPoint", "Run", "Observe");
        var name = $"LeavePastNextTryShapes{optimization}{target}{(optimizedIl ? "Release" : "Debug")}";
        var assembly = optimizedIl
            ? assets.CompileOptimizedSource(name, source)
            : assets.CompileSource(name, source);
        var result = NetWasmCompiler.Compile(new(assembly, [assets.CoreLib], entryType,
            AsyncObservationEntry.MethodName,
            [],
            Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0",
            EntryPointKind: CompilerEntryPointKind.ManagedExecutable,
            Optimization: optimization));

        var wrong = Expected.Where(pair => pair.Expected != CompilerTestSupport.ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, pair.Shape, target, result.StaticDataEnd,
                callbackEntry: true, inputArgument: true))
            .Select(pair => $"{pair.Shape}");
        Assert.Equal("", string.Join(",", wrong));
    }

    // What desktop .NET returns for each shape, from Debug and Release IL.
    private static readonly ImmutableArray<(int Shape, int Expected)> Expected =
    [
        (0, 53),
        (1, 39),
        (2, 74),
        (3, 122),
        (4, 45),
        (5, 68),
        (6, 65),
        (7, 53),
        (8, 10),
    ];
}
