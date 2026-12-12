// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// A wait that runs a queued task inline must take it off the reactor scheduler's queue. Before that, every
// Task.Run(...).Result left a host-loop entry that kept its finished task alive until the loop next turned.
// The fixture counts how many of 2,000 such tasks survive a collection; see docs/corelib-runtime.md.
public sealed class TaskSchedulerInlineReleaseTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData("Debug-Wasm32-Direct-Linked")]
    [InlineData("Debug-Wasm64-Direct-Linked")]
    [InlineData("Release-Wasm32-Direct-Linked")]
    [InlineData("Release-Wasm64-Direct-Linked")]
    [InlineData("Debug-Wasm32-Optimized-Linked")]
    [InlineData("Debug-Wasm64-Optimized-Linked")]
    [InlineData("Release-Wasm32-Optimized-Linked")]
    [InlineData("Release-Wasm64-Optimized-Linked")]
    public void WaitingOnAQueuedTaskReleasesItWithoutALoopTurn(string cell)
    {
        using var stream = typeof(TaskSchedulerInlineReleaseTests).Assembly.GetManifestResourceStream(
            "Correctness/HostFixtures/TaskSchedulerInlineRelease/Program.cs.txt");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        runner.Run(new("TaskSchedulerInlineRelease", "TaskSchedulerInlineReleaseContracts", reader.ReadToEnd(), [42])
        {
            ExpectedReturnValue = 42,
            RequiresReactor = true,
            WasmEntryMethod = "RunReactor",
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection |
                OracleRuntimeCapabilities.WeakReferenceClearing,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });
    }
}
