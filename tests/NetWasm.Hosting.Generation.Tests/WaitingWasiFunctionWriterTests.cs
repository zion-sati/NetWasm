// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class WaitingWasiFunctionWriterTests
{
    private const string TimerName = "[async-lower]wait-for";
    private static readonly WasmFunctionImport Timer = new("wasi:clocks/monotonic-clock@0.3.2", TimerName);

    [Theory]
    [InlineData("[subtask-cancel]", "waits.subtasks.cancel")]
    [InlineData("[subtask-drop]", "waits.subtasks.drop")]
    [InlineData("[waitable-join]", "waits.waitables.join")]
    [InlineData("[waitable-set-new]", "waits.waitables.createSet")]
    [InlineData("[waitable-set-wait]", "waits.waitables.waitInPlace")]
    public void OnlyAProgramWithACallDoneLaterWaits(string name, string code)
    {
        var import = new WasmFunctionImport("$root", name);
        Assert.All(new[] { Timer, new("wasi:http/client@0.3.2", "[async-lower]send") }, later =>
        {
            var waiting = Writer().Write(Request(import, later), import)!;
            Assert.Equal(code, waiting.Code.Code);
            Assert.Equal("waits", waiting.State?.Variable);
        });
        var never = Writer().Write(Request(import, new("wasi:clocks/system-clock@0.3.2", TimerName)), import)!;
        Assert.Equal("unexpectedWait", never.Code.Code);
        Assert.Null(never.State);
    }

    [Fact]
    public void ATimerIsASubtaskOfTheProgramsWaits()
    {
        var table = new HostWasiTableWriter(Writer()).Write(Request(Timer));
        Assert.Equal("""
            (host, wasi) {
                const canonical = createCanonicalMemory32(host);
                const waits = createWaits(host, canonical);
                return {
                ["wasi:clocks/monotonic-clock@0.3.2"]: {
                  ["[async-lower]wait-for"]: waitFor(waits.subtasks),
                },
                };
              }
            """.ReplaceLineEndings("\n"), table.Code);
        Assert.Equal(["waitFor", "createWaits", "createCanonicalMemory32"], table.Helpers.Select(helper => helper.Name));
    }

    [Theory]
    [InlineData("$root", "[thread-yield]")]
    [InlineData("app", "[waitable-join]")]
    [InlineData("wasi:clocks/monotonic-clock@0.3.2", "now")]
    public void EveryOtherImportIsTheNextWriters(string module, string name)
    {
        var own = new HostWasiFunction(new("own"), null);
        var import = new WasmFunctionImport(module, name);
        Assert.Same(own, Writer(own).Write(Request(import, Timer), import));
        Assert.Null(Writer().Write(Request(import, Timer), import));
    }

    [Fact]
    public void RequiresItsArguments()
    {
        Assert.Throws<ArgumentNullException>("others", () => new WaitingWasiFunctionWriter(null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer().Write(null!, Timer));
        Assert.Throws<ArgumentNullException>("import", () => Writer().Write(Request(), null!));
    }

    private static WaitingWasiFunctionWriter Writer(HostWasiFunction? others = null) => new(new Fixed(others));

    private static JavaScriptHostRequest Request(params WasmFunctionImport[] imports) => new(
        new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [.. imports], "");

    private sealed class Fixed(HostWasiFunction? function) : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => function;
    }
}
