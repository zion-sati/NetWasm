// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

public sealed class TaskDisposalContractCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void DerivedDisposalAndCompletionSemanticsMatchDesktop(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var executor = (ICompilationScenarioExecutor)new CompilationScenarioExecutor(assets);
        Assert.Equal(42, executor.Execute(new CompilationScenario(
            "TaskDisposalFixture", Source, "TaskDisposalFixture.EntryPoint", false, target, 41, [])
        { Optimization = FinalWasmOptimization.None }));
    }

    private const string Source = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        namespace TaskDisposalFixture;
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var ran = 0;
                var pending = new ObservedTask(() => { ran++; });
                try { pending.Dispose(); return 1; } catch (InvalidOperationException) { }
                if (pending.TrueCalls != 1 || ran != 0) return 2;
                pending.Cleanup(false);
                if (pending.FalseCalls != 1) return 3;
                try { pending.Dispose(); return 4; } catch (InvalidOperationException) { }
                var completed = new ObservedTask(() => { ran++; });
                completed.RunSynchronously();
                if (!completed.IsCompleted || ran != 1) return 5;
                completed.Dispose(); completed.Dispose(); ((IDisposable)completed).Dispose();
                if (completed.TrueCalls != 3 || completed.FalseCalls != 0) return 6;
                var result = Task.FromResult(42); result.Dispose(); result.Dispose();
                if (result.GetAwaiter().GetResult() != 42) return 7;
                // Only a task FromResult shares among its callers outlives its disposal.
                if (!Disposes(Task.FromResult(42)) || !Disposes(Task.FromResult("a")) || !Disposes(Task.FromResult(1L))) return 10;
                if (Disposes(Task.FromResult(5)) || Disposes(Task.FromResult(true)) || Disposes(Task.FromResult(0L)) ||
                    Disposes(Task.FromResult<string>(null)) || !ReferenceEquals(Task.FromResult(5), Task.FromResult(5))) return 11;
                var error = new Exception("failure");
                var faulted = Task.FromException(error); faulted.Dispose();
                if (!faulted.IsFaulted || faulted.Exception.InnerException != error) return 8;
                var canceled = Task.FromCanceled(new CancellationToken(true)); canceled.Dispose();
                if (!canceled.IsCanceled) return 9;
                Task.CompletedTask.Dispose(); Task.CompletedTask.GetAwaiter().GetResult();
                return input + 1;
            }
            private static bool Disposes(Task task)
            {
                task.Dispose();
                try { return !((IAsyncResult)task).AsyncWaitHandle.WaitOne(0); }
                catch (ObjectDisposedException) { return true; }
            }
        }
        public sealed class ObservedTask : Task
        {
            public int TrueCalls;
            public int FalseCalls;
            public ObservedTask(Action action) : base(action) { }
            public void Cleanup(bool disposing) { Dispose(disposing); }
            protected override void Dispose(bool disposing)
            {
                if (disposing) TrueCalls++; else FalseCalls++;
                base.Dispose(disposing);
            }
        }
        """;
}
