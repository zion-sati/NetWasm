// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A program a test runs that never finishes is stopped at the limit and fails its test, naming the run, its input and
// the test case, instead of holding the lane; the environment sets the limit for a slow machine.
public sealed class ProcessExitsTests
{
    private const string Source = """
        namespace LoopsForever;
        public static class EntryPoint
        {
            private static int s_stop;

            public static int Run(int input)
            {
                var value = input;
                while (s_stop == 0) value = value * 31 + 7;
                return value;
            }
        }
        """;

    // A compiled program whose loop never exits (as a structure that drops the loop's exit would leave it).
    [Fact]
    public void AProgramThatLoopsForeverFailsWithTheTimeout()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("LoopsForever", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "LoopsForever.EntryPoint", "Run",
            [new("run", "LoopsForever.EntryPoint", "Run")], Optimization: FinalWasmOptimization.Oz,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        using (ProcessExits.Scope(TimeSpan.FromSeconds(3)))
        {
            var failure = Assert.Throws<TimeoutException>(() => ExecuteWithStandardWasiNode(
                result.ApplicationModule, assets.Directory, 5, WasmTarget.Wasm32, result.StaticDataEnd));
            Assert.Contains("with input 5 (Wasm32)", failure.Message, StringComparison.Ordinal);
            Assert.Contains(nameof(AProgramThatLoopsForeverFailsWithTheTimeout), failure.Message, StringComparison.Ordinal);
            Assert.Contains(ProcessExits.LimitVariable, failure.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task BothWaitsStopTheProcessAtTheLimit()
    {
        using var scope = ProcessExits.Scope(TimeSpan.FromSeconds(1));

        using var waited = Loop();
        Assert.Contains("node looping", Assert.Throws<TimeoutException>(() => ProcessExits.Wait(waited, "node looping")).Message,
            StringComparison.Ordinal);
        Assert.True(waited.HasExited);
        using var awaited = Loop();
        await Assert.ThrowsAsync<TimeoutException>(() => ProcessExits.WithinLimit(awaited, "node looping"));
        Assert.True(awaited.HasExited);

        using var quick = Process.Start(new ProcessStartInfo("node", ["-e", "process.exitCode = 3"]))!;
        ProcessExits.Wait(quick, "node exiting");
        Assert.Equal(3, quick.ExitCode);
        Assert.Throws<ArgumentNullException>(() => ProcessExits.Wait(null!, "nothing"));
        await Assert.ThrowsAsync<ArgumentNullException>(() => ProcessExits.WithinLimit(null!, "nothing"));
    }

    [Fact]
    public void TheEnvironmentSetsTheLimitInSecondsAndAScopeOverridesIt()
    {
        Assert.Equal(TimeSpan.FromMinutes(10), ProcessExits.Configured(null));
        Assert.Equal(TimeSpan.FromMinutes(10), ProcessExits.Configured(" "));
        Assert.Equal(TimeSpan.FromSeconds(90), ProcessExits.Configured("90"));
        foreach (var invalid in new[] { "0", "-5", "1.5", "ten" })
        {
            Assert.Contains(ProcessExits.LimitVariable,
                Assert.Throws<InvalidOperationException>(() => ProcessExits.Configured(invalid)).Message, StringComparison.Ordinal);
        }
        var before = ProcessExits.Limit;
        using (ProcessExits.Scope(TimeSpan.FromSeconds(7)))
        {
            Assert.Equal(TimeSpan.FromSeconds(7), ProcessExits.Limit);
        }
        Assert.Equal(before, ProcessExits.Limit);
    }

    private static Process Loop() => Process.Start(new ProcessStartInfo("node", ["-e", "for (;;) {}"]))!;
}
