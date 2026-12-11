// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// The default task scheduler's queue as programs reach it; see docs/corelib-runtime.md, "Queued tasks and waits". Its
// turns on the host's event loop are ManagedExecutableAsyncMainCompilationTests.TaskSemanticsMatchDesktopInWasmtime's.
public sealed class TaskSchedulerQueueTests(CorrectnessTestRunner runner)
{
    // Waits that never yield to the event loop, on the linked runtime, where collections clear weak references: the
    // queue grows past its first four slots after waits moved its head, waits in queue order release every task, and a
    // wait on a task queued between others runs it at once and once only.
    [Theory]
    [InlineData("Debug-Wasm32-Direct-Linked")]
    [InlineData("Debug-Wasm64-Direct-Linked")]
    [InlineData("Release-Wasm32-Direct-Linked")]
    [InlineData("Release-Wasm64-Direct-Linked")]
    [InlineData("Debug-Wasm32-Optimized-Linked")]
    [InlineData("Debug-Wasm64-Optimized-Linked")]
    [InlineData("Release-Wasm32-Optimized-Linked")]
    [InlineData("Release-Wasm64-Optimized-Linked")]
    public void WaitsRunQueuedTasksOnceAndReleaseThem(string cell) =>
        runner.Run(new("TaskSchedulerQueue", "TaskSchedulerQueueContracts", Source(), [42])
        {
            ExpectedReturnValue = 42,
            RequiresReactor = true,
            WasmEntryMethod = "RunReactor",
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection |
                OracleRuntimeCapabilities.WeakReferenceClearing,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private static string Source()
    {
        using var stream = typeof(TaskSchedulerQueueTests).Assembly.GetManifestResourceStream(
            "Correctness/HostFixtures/TaskSchedulerQueue/Program.cs.txt");
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
