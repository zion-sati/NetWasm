// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Packages a socket program, runs it in Wasmtime with the network, and checks what it prints.
internal static class SocketTimeoutPrograms
{
    internal static async Task Run(string source, ManagedExecutableCompletionShape completion, string expected)
    {
        using var assets = TestAssets.Create();
        await Run(assets, source, completion, expected);
    }

    internal static async Task Run(
        TestAssets assets, string source, ManagedExecutableCompletionShape completion, string expected, params string[] host)
    {
        var assembly = ManagedExecutableAsyncMainCompilationTests.CompileExecutable(assets, true, source);
        var component = await ManagedExecutableAsyncMainCompilationTests.PackageProgram(
            assets, assembly, completion, optimization: TestOptimization.Default, compilerOptimization: TestOptimization.Default);

        // Bounded from outside: a transfer that never times out blocks the program's only thread, so nothing in the program
        // can report it. The programs' own waits add up to less than 20 seconds.
        (int ExitCode, string Output, string Error) run;
        using (ProcessExits.Scope(TimeSpan.FromSeconds(60)))
        {
            run = await ManagedExecutableAsyncMainCompilationTests.RunWasmtimeWithOutput(
                assets.Root, ["-S", "inherit-network", .. host, component]);
        }

        var report = $"exit code {run.ExitCode} at {TestOptimization.Default}\nstdout:\n{run.Output}\nstderr:\n{run.Error}";
        TestContext.Current.SendDiagnosticMessage(report);
        Assert.True(expected.ReplaceLineEndings("\n") == run.Output.ReplaceLineEndings("\n"), report);
        Assert.True(run.ExitCode == 0, report);
    }
}
