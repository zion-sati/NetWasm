// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A page's host runs scheduled work through the event loop's export, so every way to schedule work must keep it, also when
// it is the program's only one. A program without any has no loop.
public sealed class EventLoopExportCompilationTests
{
    private const string Loop = "netwasm.events.run";

    private static string Source(string schedules) => $$"""
        using System;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Schedules;

        public static class EntryPoint
        {
            public static int Done;

            public static int Run(int input)
            {
                {{schedules}}
                return Done + input;
            }

            public static async Task Yields()
            {
                await Task.Yield();
                Done++;
            }

            public static async Task Delays()
            {
                await Task.Delay(1);
                Done++;
            }
        }
        """;

    [Theory]
    [InlineData("_ = Delays();")]
    [InlineData("_ = Yields();")]
    [InlineData("_ = Task.Run(() => Done++);")]
    [InlineData("_ = new Timer(_ => Done++, null, 1, Timeout.Infinite);")]
    [InlineData("new CancellationTokenSource(1).Token.Register(() => Done++);")]
    [InlineData("ThreadPool.QueueUserWorkItem(_ => Done++);")]
    public void AnyWayToScheduleWorkKeepsTheLoop(string schedules)
    {
        using var assets = TestAssets.Create();

        Assert.Contains(Loop, Exports(assets, schedules));
    }

    [Theory]
    [InlineData("Done++;")]
    [InlineData("Done += Task.FromResult(input).Result;")]
    public void AProgramThatSchedulesNothingHasNoLoop(string schedules)
    {
        using var assets = TestAssets.Create();

        Assert.DoesNotContain(Loop, Exports(assets, schedules));
    }

    // A build that keeps its code for the next one finds the first work an edit schedules.
    [Fact]
    public void AnEditThatSchedulesTheFirstWorkAddsTheLoop()
    {
        using var assets = TestAssets.Create();
        var units = Path.Combine(assets.Directory, "units");

        Assert.DoesNotContain(Loop, Exports(assets, "Done++;", units));
        Assert.Contains(Loop, Exports(assets, "_ = Delays();", units));
        Assert.DoesNotContain(Loop, Exports(assets, "Done++;", units));
    }

    private static IReadOnlyList<string> Exports(TestAssets assets, string schedules, string? units = null)
    {
        var options = CreateReactorOptions(assets, assets.CompileOptimizedSource("Schedules", Source(schedules)),
            "Schedules.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            // What a page's program is. Any other kind has no exported loop to keep or leave out.
            UseJavaScriptExportBoundary = true,
            EntryPointKind = CompilerEntryPointKind.Library,
        };
        if (units is not null)
        {
            options = options with { Optimization = FinalWasmOptimization.O0, CompiledUnits = true, IntermediateOutputPath = units };
        }
        return WasmModuleInspection.ReadExportNames(NetWasmCompiler.Compile(options).ApplicationModule);
    }
}
