// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A try nested in a protected region that leaves past the region's next try: a try/catch before a loop whose condition
// sits at its bottom, after the loop's own try, inside an async method's try whose finally awaits. Release IL at O0
// structures that leave's continuation on its own, which once ran on past the region's end and through the next try's
// blocks without placing its group, and failed NW1011 ("Executing leave block ... has no active structured
// continuation"). System.ComponentModel.DataAnnotations.Validator.GetValidationErrorsAsync has the shape (its foreach
// starts the tasks). Each shape runs as an asynchronous Main, and its result, finally count and catch count, folded
// into an exit code, must be what desktop .NET computes from Debug and Release IL alike.
public sealed class LeaveToLoopConditionPastNextTryCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;

        namespace LoopConditionPastNextTry;

        public static class EntryPoint
        {
            public const int ShapeCount = 6;

            private static Task<int>? s_pending;
            private static int s_finally;
            private static int s_caught;

            public static int Run(int input)
            {
                s_finally = 0;
                s_caught = 0;
                s_pending = input switch
                {
                    0 => AwaitInLoopAfterTry(3, -1, false),
                    1 => AwaitInLoopAfterTry(4, 2, false),
                    2 => AwaitInLoopAfterTry(2, -1, true),
                    3 => FirstCompleted([1, 0, 2], breakOnFirst: false),
                    4 => FirstCompleted([3, 5], breakOnFirst: true),
                    _ => FirstCompleted([], breakOnFirst: false),
                };
                return input + 1;
            }

            // The result, the finally's and the catches' counts, folded under 128 for an exit code.
            public static int Observe() =>
                s_pending is not { IsCompleted: true } pending ? 126
                : pending.IsFaulted || pending.IsCanceled ? 127
                : (pending.Result * 7 + s_finally * 3 + s_caught) & 0x7f;

            private static async Task Step(int iteration, int throwAt)
            {
                await Task.Yield();
                if (iteration == throwAt) throw new InvalidOperationException();
            }

            private static int Prepare(bool fail) => fail ? throw new FormatException() : 1;

            // A try/catch before a loop whose condition is at its bottom: the try leaves to the condition, past the loop's own
            // try, all inside a try whose finally awaits.
            private static async Task<int> AwaitInLoopAfterTry(int count, int throwAt, bool failFirst)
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

            private static async Task<int> Check(int value)
            {
                await Task.Yield();
                return value;
            }

            // Validator.GetValidationErrorsAsync's shape: a linked token source, a foreach that starts the tasks, then a loop
            // over the first completed one, inside a try whose finally awaits the rest.
            private static async Task<int> FirstCompleted(int[] values, bool breakOnFirst)
            {
                var errors = 0;
                using var linked = new CancellationTokenSource();
                var tasks = new List<Task<int>>(values.Length);
                try
                {
                    foreach (var value in values) tasks.Add(Check(value));
                    while (tasks.Count > 0)
                    {
                        var completed = await Task.WhenAny(tasks).ConfigureAwait(false);
                        tasks.Remove(completed);
                        int result;
                        try { result = await completed.ConfigureAwait(false); }
                        catch (OperationCanceledException) when (linked.IsCancellationRequested) { s_caught++; continue; }
                        if (result != 0)
                        {
                            errors++;
                            if (breakOnFirst) { linked.Cancel(); break; }
                        }
                    }
                }
                finally
                {
                    if (tasks.Count > 0)
                    {
                        linked.Cancel();
                        foreach (var remaining in tasks)
                        {
                            try { await remaining.ConfigureAwait(false); }
                            catch { }
                        }
                    }
                    s_finally++;
                }
                return errors * 10 + tasks.Count;
            }
        }
        """;

    public static TheoryData<FinalWasmOptimization, WasmTarget, bool> Cases()
    {
        var cases = new TheoryData<FinalWasmOptimization, WasmTarget, bool>();
        foreach (var level in new[] { FinalWasmOptimization.O0, FinalWasmOptimization.Oz })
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
            Source, "LoopConditionPastNextTry.EntryPoint", "Run", "Observe");
        var name = $"LoopConditionPastNextTry{optimization}{target}{(optimizedIl ? "Release" : "Debug")}";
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
            .Select(pair => pair.Shape);
        Assert.Equal("", string.Join(",", wrong));
    }

    // What desktop .NET returns for each shape, from Debug and Release IL.
    private static readonly ImmutableArray<(int Shape, int Expected)> Expected =
    [
        (0, 52),
        (1, 53),
        (2, 32),
        (3, 15),
        (4, 80),
        (5, 3),
    ];
}
