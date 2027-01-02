// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class ServedWasiFunctionTests
{
    private const string Clock = "wasi:clocks/system-clock";
    private const string ClockModule = "cm32p2|wasi:clocks/system-clock@0.3";

    [Theory]
    [InlineData("wasi:cli/environment", "get-initial-cwd", "getInitialCwd", "serveDirectory")]
    [InlineData("wasi:cli/environment", "get-environment", "getEnvironment", "serveEnvironment")]
    [InlineData("wasi:clocks/monotonic-clock", "now", "now", "serveU64")]
    [InlineData(Clock, "now", "now", "serveInstant")]
    [InlineData("wasi:random/insecure", "get-insecure-random-u64", "getInsecureRandomU64", "serveU64")]
    [InlineData("wasi:random/insecure-seed", "get-insecure-seed", "getInsecureSeed", "serveSeed")]
    [InlineData("wasi:random/random", "get-random-bytes", "getRandomBytes", "serveBytes")]
    public void TheProgramGetsWhatTheAppsFunctionReturns(string name, string import, string function, string serve)
    {
        var served = Writer(new Unasked()).Write(Request(new ServedWasiInterface(name, null)), new($"cm64p2|{name}@0.3", import));
        Assert.Null(served!.State);
        Assert.Equal($"serveFunction(host, \"{name} {function}\", {serve}(canonical, suppliedFunction(wasi.modules, \"{name}\", \"{function}\")))",
            served.Code.Code);
        Assert.Equal(["serveFunction", serve, "suppliedFunction"], served.Code.Helpers.Select(helper => helper.Name));
    }

    [Fact]
    public void AWaitOfTheAppsIsASubtask()
    {
        const string Monotonic = "wasi:clocks/monotonic-clock";
        var served = Writer(new Unasked()).Write(Request(new ServedWasiInterface(Monotonic, null)), new($"{Monotonic}@0.3.2", "[async-lower]wait-for"))!;
        Assert.Equal($"serveFunction(host, \"{Monotonic} waitFor\", serveWait(host, waits.subtasks, suppliedFunction(wasi.modules, \"{Monotonic}\", \"waitFor\")))",
            served.Code.Code);
        Assert.Same(HostWasiStates.Waits, served.State);
    }

    [Fact]
    public void AnInterfaceIsTheAppsAsAWhole()
    {
        var own = new HostWasiFunction(new("own"), null);
        var writer = Writer(new Fixed(own));
        var request = Request(new ServedWasiInterface(Clock, null), new ServedWasiInterface("wasi:cli/exit", null));
        Assert.Null(writer.Write(request, new(ClockModule, "[async-lower]wait-for")));
        Assert.Null(writer.Write(request, new("cm32p2|wasi:cli/exit@0.3", "exit")));
        Assert.Same(own, writer.Write(request, new("cm32p2|wasi:random/random@0.3", "get-random-u64")));
        Assert.Same(own, writer.Write(request, new("app", "now")));
    }

    // The app's module is found under the name the project gives it.
    [Theory]
    [InlineData("@0.3")]
    [InlineData("@0.3.1")]
    public void TheProjectMayNameTheVersion(string version)
    {
        var served = Writer(new Unasked()).Write(Request(new ServedWasiInterface(Clock + version, null)), new(ClockModule, "now"));
        Assert.Equal($"serveFunction(host, \"{Clock} now\", serveInstant(canonical, suppliedFunction(wasi.modules, \"{Clock}{version}\", \"now\")))",
            served!.Code.Code);
    }

    [Fact]
    public void ABundledModulesFunctionsAreImportedByName()
    {
        var served = new ServedFunctionCalleeWriter(ServedFunctionCalleeWriter.SuppliedFunction).Write(new(Clock, "file:///app/clock.mjs"), "now");
        Assert.Equal("wasi_clocks_system_clock_now", served.Code);
        Assert.Equal("""
            import { two } from "./js/a.mjs";
            import { now as wasi_clocks_system_clock_now } from "file:///app/clock.mjs";

            """.ReplaceLineEndings("\n"), new HostHelperImportWriter("./js").Write([.. served.Helpers, new("a.mjs", "two")]));
    }

    [Fact]
    public void NamesAnInterfaceNoAppCanServe()
    {
        var finder = new UnservableInterfaceFinder(["wasi:random/random", Clock]);
        Assert.Null(finder.Find(Request(new ServedWasiInterface(Clock, null))));
        Assert.Equal($"an app cannot serve wasi:cli/exit, only {Clock}, wasi:random/random of WASI 0.3",
            finder.Find(Request(new(Clock, null), new("wasi:cli/exit", null))));
        Assert.StartsWith($"an app cannot serve {Clock}@0.4,", finder.Find(Request(new ServedWasiInterface($"{Clock}@0.4", null))), StringComparison.Ordinal);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var (served, callees, others) = (ServedWasiFunctions.All, new ServedFunctionCalleeWriter(ServedFunctionCalleeWriter.SuppliedFunction), new Unasked());
        Assert.Throws<ArgumentNullException>("served", () => new ServedWasiFunctionWriter(null!, callees, others));
        Assert.Throws<ArgumentNullException>("callees", () => new ServedWasiFunctionWriter(served, null!, others));
        Assert.Throws<ArgumentNullException>("others", () => new ServedWasiFunctionWriter(served, callees, null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer(others).Write(null!, new("app", "f")));
        Assert.Throws<ArgumentNullException>("import", () => Writer(others).Write(Request(), null!));
        Assert.Throws<ArgumentNullException>("served", () => callees.Write(null!, "now"));
        Assert.Throws<ArgumentException>("functionName", () => callees.Write(new(Clock, null), ""));
        Assert.Throws<ArgumentNullException>("interfaces", () => new UnservableInterfaceFinder(null!));
        Assert.Throws<ArgumentNullException>("request", () => new UnservableInterfaceFinder([]).Find(null!));
        Assert.Throws<ArgumentNullException>("wasi", () => new HostProgramWriterFactory(null!, HostCallees.Create()));
    }

    private static ServedWasiFunctionWriter Writer(IHostWasiFunctionWriter others) =>
        new(ServedWasiFunctions.All, new ServedFunctionCalleeWriter(ServedFunctionCalleeWriter.SuppliedFunction), others);

    private static JavaScriptHostRequest Request(params ServedWasiInterface[] served) =>
        new(new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []), [], "") { ServedInterfaces = [.. served] };

    private sealed class Fixed(HostWasiFunction function) : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => function;
    }

    private sealed class Unasked : IHostWasiFunctionWriter
    {
        public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import) => throw new InvalidOperationException();
    }
}
