// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HostProgramWriterTests
{
    private const string HostModule = "netwasm.host.v1";
    private static readonly HostInteropManifest Empty = new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [], []);

    [Theory]
    [InlineData("app", "A.b", "hostFunction(modules, \"app\", \"A.b\", observeImport)", "hostFunction")]
    [InlineData(HostModule, "error_take", "host.errors.services.error_take", null)]
    [InlineData(HostModule, "globalThis.console.log", "globalFunction(\"globalThis.console.log\")", "globalFunction")]
    public void FindsAFunctionWhereItLives(string module, string name, string code, string? helper) =>
        ExpressionAssert.Equal(code, helper is null ? [] : [$"host-function.mjs#{helper}"],
            HostCallees.Create().Write(new(module, name, [], "void")));

    [Theory]
    [InlineData("error_pending_managed", "pendingManagedError(host)", "host-error-services.mjs#pendingManagedError")]
    [InlineData("value_copy", "copyValue(host)", "host-value-services.mjs#copyValue")]
    [InlineData("value_kind", "valueKind(host)", "host-value-services.mjs#valueKind")]
    [InlineData("value_release", "releaseValue(host)", "host-value-services.mjs#releaseValue")]
    [InlineData("object_get_bytes", "getProperty", "host-object-services.mjs#getProperty")]
    [InlineData("output_write", "writeOutput(host)", "host-output.mjs#writeOutput")]
    [InlineData("host_module", "boundModule(modules)", "host-object-services.mjs#boundModule")]
    public void FindsAServiceOfTheRuntime(string name, string code, string helper) =>
        ExpressionAssert.Equal(code, [helper], HostCallees.Create().Write(new(HostModule, name, [], "void")));

    [Fact]
    public void AnAppsFunctionMayHaveAServicesName() =>
        Assert.StartsWith("hostFunction(modules, \"app\", \"value_kind\"", HostCallees.Create().Write(new("app", "value_kind", [], "void"))!.Code,
            StringComparison.Ordinal);

    // Methods that import one function have an import each, named after the function with an ordinal.
    [Theory]
    [InlineData("app", "A.b", "hostFunction(modules, \"app\", \"A.b\", observeImport)", "hostFunction")]
    [InlineData(HostModule, "error_take", "host.errors.services.error_take", null)]
    [InlineData(HostModule, "globalThis.console.log", "globalFunction(\"globalThis.console.log\")", "globalFunction")]
    public void FindsTheFunctionOfAnImportWithAnotherName(string module, string name, string code, string? helper) =>
        ExpressionAssert.Equal(code, helper is null ? [] : [$"host-function.mjs#{helper}"],
            HostCallees.Create().Write(new(module, name + "#1", [], "void") { Function = name }));

    [Fact]
    public void NamesAHostFunctionItDoesNotHave()
    {
        var finder = new UnsupportedHostServiceFinder(HostCallees.Create());
        Assert.Null(finder.Find(Request(new("app", "f", [], "void"), new(HostModule, "value_copy", ["i32"], "i32"))));
        Assert.Equal("it calls the host function unknown, which NetWasm does not have",
            finder.Find(Request(new("app", "f", [], "void"), new(HostModule, "unknown", ["i32"], "i32"))));
    }

    [Fact]
    public void GroupsImportsByModuleAndFindsEachOnce()
    {
        var table = new HostImportTableWriter(HostCallees.Create(), new EchoImports()).Write(Request(
            new("z", "one", [], "void"), new(HostModule, "error_take", [], "i32"), new("a", "two", [], "void"), new("z", "three", [], "void")));
        Assert.Equal("""
            (host, { modules, services, observeImport }) {
                openErrorChannel(host);
                const f0 = hostFunction(modules, "z", "one", observeImport);
                const f1 = host.errors.services.error_take;
                const f2 = hostFunction(modules, "a", "two", observeImport);
                const f3 = hostFunction(modules, "z", "three", observeImport);
                return {
                ["a"]: {
                  ["two"]: echo(f2),
                },
                ["netwasm.host.v1"]: {
                  ...services,
                  ["error_take"]: echo(f1),
                },
                ["z"]: {
                  ["one"]: echo(f0),
                  ["three"]: echo(f3),
                },
                };
              }
            """.ReplaceLineEndings("\n"), table.Code);
        Assert.Equal(["openErrorChannel", "hostFunction", "echo"], table.Helpers.Select(helper => helper.Name).Distinct());
    }

    [Fact]
    public void AFunctionImportedUnchangedComesFromItsModule()
    {
        var interop = Empty with { ImportModules = ["app", "trimmed"], Imports = [new("app", "f#1", [], "void") { Function = "f" }] };
        var table = new HostImportTableWriter(HostCallees.Create(), new EchoImports()).Write(new(interop, [new("app", "f"), new("app", "g"), new("app", "f#1")], ""));
        Assert.Contains("""
                ["app"]: {
                  ["f#1"]: echo(f0),
                  ["f"]: hostModule(modules, "app")["f"],
                  ["g"]: hostModule(modules, "app")["g"],
                },
            """.ReplaceLineEndings("\n"), table.Code, StringComparison.Ordinal);
        Assert.DoesNotContain("trimmed", table.Code, StringComparison.Ordinal);
        Assert.Contains(new HostHelper("host-function.mjs", "hostModule") { ReadsModules = true }, table.Helpers);
        Assert.Empty(new JavaScriptHostRequest(interop, [new("app", "f#1"), new("other", "h")], "").UnchangedImports);
    }

    [Fact]
    public void ListsExportsByName()
    {
        var table = new HostExportTableWriter(new EchoExports()).Write(new(Empty with { Exports = [new("b", [], "void"), new("a", [], "void")] }, [], ""));
        Assert.Equal("(host) {\n    return Object.freeze({\n      [\"b\"]: echo,\n      [\"a\"]: echo,\n    });\n  }", table.Code);
        Assert.Equal(2, table.Helpers.Length);
    }

    [Fact]
    public void RefusesAnImportOrExportNoWriterTakes()
    {
        var imports = new HostImportTableWriter(HostCallees.Create(), new CompositeHostImportWriter([]));
        Assert.Throws<InvalidOperationException>(() => imports.Write(Request(new HostInteropImport("app", "f", [], "void"))));
        Assert.Throws<InvalidOperationException>(() => imports.Write(Request(new HostInteropImport(HostModule, "unknown", [], "i32"))));
        var exports = new HostExportTableWriter(new CompositeHostExportWriter([]));
        Assert.Throws<InvalidOperationException>(() => exports.Write(new(Empty with { Exports = [new("f", [], "void")] }, [], "")));
    }

    [Fact]
    public void CompositesUseTheFirstWriterThatAnswers()
    {
        Assert.Equal("echo(f)", new CompositeHostImportWriter([new CompositeHostImportWriter([]), new EchoImports()])
            .Write(new("app", "f", [], "void"), "f")?.Code);
        Assert.Equal("echo", new CompositeHostExportWriter([new CompositeHostExportWriter([]), new EchoExports()])
            .Write(new("f", [], "void"))?.Code);
    }

    [Fact]
    public void ImportsEachHelperOnceInAFixedOrder() =>
        Assert.Equal("import { a, b } from \"@x/js/m.mjs\";\nimport { c } from \"@x/js/n.mjs\";\n",
            new HostHelperImportWriter("@x/js").Write([new("n.mjs", "c"), new("m.mjs", "b"), new("m.mjs", "a"), new("m.mjs", "b")]));

    [Theory]
    [InlineData("capture_managed_exception_v1", "captureManagedException(host)", "host-exception-payloads.mjs", "captureManagedException")]
    [InlineData("interop_copy_string_utf16", "copyString(host)", "host-string-services.mjs", "copyString")]
    [InlineData("interop_release_handle", "releaseInteropHandle(host)", "host-string-services.mjs", "releaseInteropHandle")]
    [InlineData("interop_release_subscription", "interopHandles(host).releaseSubscription", "host-interop-handles.mjs", "interopHandles")]
    [InlineData("interop_string_length", "stringLength(host)", "host-string-services.mjs", "stringLength")]
    public void AProgramHasTheRuntimesFunctionsItImports(string name, string code, string module, string helper)
    {
        var writer = new HostImportTableWriter(HostCallees.Create(), new EchoImports());
        var import = new WasmFunctionImport(HostModule, name);
        var table = writer.Write(Request() with { Imports = [import] });
        Assert.Contains($"[\"{name}\"]: {code},", table.Code, StringComparison.Ordinal);
        Assert.Equal([new(module, helper)], table.Helpers);
        Assert.DoesNotContain(helper, writer.Write(Request() with { Imports = [import with { Module = "app" }] }).Code, StringComparison.Ordinal);
    }

    // Its page then carries neither the handle table nor the error channel.
    [Fact]
    public void AProgramWithoutInteropHasOnlyTheCrashReport()
    {
        var table = new HostImportTableWriter(HostCallees.Create(), new EchoImports())
            .Write(Request() with { Imports = [new(HostModule, "report_terminal_exception_v2")] });
        Assert.Equal("""
            (host, { modules, services, observeImport }) {
                return {
                ["netwasm.host.v1"]: {
                  ...services,
                },
                };
              }
            """.ReplaceLineEndings("\n"), table.Code);
        Assert.Empty(table.Helpers);
    }

    // Only a program that can end in the middle of its own code asks for it, such as one with finalizers.
    [Fact]
    public void AProgramThatEndsMidwayHasTheFunction()
    {
        var writer = new HostImportTableWriter(HostCallees.Create(), new EchoImports());
        var table = writer.Write(Request() with { Imports = [new("netwasm.host.v1", "raise_terminal_exception")] });
        Assert.Contains("[\"raise_terminal_exception\"]: endProgram(host.reporter, host.halt),", table.Code, StringComparison.Ordinal);
        Assert.Contains(new("host-program-end.mjs", "endProgram"), table.Helpers);
        Assert.DoesNotContain(new("host-program-end.mjs", "endProgram"), writer.Write(Request()).Helpers);
    }

    [Fact]
    public void WritesAProgramsDelegates()
    {
        var interop = Empty with
        {
            Imports = [new("app", "on", ["callback"], "subscription") { Call = "status" },
                new("app", "sort", ["callback"], "void") { Call = "status" },
                new("app", "wait", ["callback", "callback"], "promise") { Call = "status" }],
            Callbacks = [new("app", "on", 0, "c.on", ["i32?"], "void"), new("app", "sort", 0, "c.sort", ["f64", "f64"], "f64"),
                new("app", "wait", 0, "c.yes", ["string"], "void"), new("app", "wait", 1, "c.no", [], "void")],
        };
        var code = new HostProgramWriterFactory(new HostWasiFunctionWriter(), HostCallees.Create()).Create(interop, "./js").Write(new(interop, [], ""));
        Assert.Contains("[\"on\"]: (a0, result) => { try { subscribe(host, ", code, StringComparison.Ordinal);
        Assert.Contains("[\"sort\"]: givingCallbacks(host, 0, [[0, callback => function (a0, a1) { enterCallback(host, callback, \"c.sort\", arguments.length, 2); ", code, StringComparison.Ordinal);
        Assert.Contains("host.exports[\"c.sort\"](callback.handle, w0, w1)", code, StringComparison.Ordinal);
        Assert.Contains("[\"wait\"]: (a0, a1, result) => { try { subscribePromise(host, ", code, StringComparison.Ordinal);
        Assert.Contains("import { enterCallback, givingCallbacks, subscribe, subscribePromise } from \"./js/host-callbacks.mjs\";", code, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(4, "cm32p2", "stageArray32", "")]
    [InlineData(8, "cm64p2", "stageArray64", "memory64")]
    public void WritesAWholeProgram(int referenceSize, string prefix, string stage, string features)
    {
        var interop = Empty with
        {
            TargetLayout = new(referenceSize, 8, 12, 8, 16, 0, referenceSize),
            Imports = [new("app", "sum", ["i32", "string"], "i32") { Call = "status" }],
            Exports = [new("send", ["bytes"], "void"), new("load", [], "string")
                { AsyncReturn = "task", StatusExport = "s", ResultExport = "r", WatchExport = "w", CompleteExport = "c" }],
        };
        var code = new HostProgramWriterFactory(new HostWasiFunctionWriter(), HostCallees.Create()).Create(interop, "./js").Write(new(interop, [new($"{prefix}|wasi:cli/exit@0.3", "exit")], "the-id"));
        Assert.StartsWith("// Generated by NetWasm from the program's imports and exports.\nimport {", code, StringComparison.Ordinal);
        Assert.Contains($"  interfaceId: \"the-id\",\n  initializeExport: \"{prefix}_initialize\",\n  createEvents: createProgramEvents,\n  createCollection: createHostCollection,\n  memoryExport: \"{prefix}_memory\",\n  stringLengthOffset: 8,\n  stringDataOffset: 12,\n  createModules: createProgramModules,\n  browserFeatures: [{features}],\n  createImports(host, {{", code, StringComparison.Ordinal);
        Assert.Contains($"  createWasiImports(host, wasi) {{\n    const canonical = createCanonicalMemory{referenceSize * 8}(host);\n", code, StringComparison.Ordinal);
        Assert.Contains("  createExports(host) {", code, StringComparison.Ordinal);
        Assert.Contains(stage + "(host, toNumbers(a0, Uint8Array))", code, StringComparison.Ordinal);
        Assert.Contains("observeTask(host, \"load\"", code, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", code, StringComparison.Ordinal);
        Assert.EndsWith("});\n", code, StringComparison.Ordinal);
    }

    // A [JSImport], a [WasmImportLinkage] import, JSHost.ImportAsync and a WASI interface the page serves.
    [Theory]
    [InlineData("app", "", "", "createProgramModules")]
    [InlineData("", "app", "", "createProgramModules")]
    [InlineData("netwasm.host.v1", "", "", "createProgramModules")]
    [InlineData("", "", "wasi:clocks/system-clock@0.3.0", "createProgramModules")]
    [InlineData("", "", "", "createNoModules")]
    public void OnlyAProgramThatFindsSomethingInAJavaScriptModuleBindsThem(string called, string unchanged, string served, string expected)
    {
        var interop = Empty with
        {
            Imports = called.Length == 0 ? [] : [new(called, "host_module", ["string"], "object") { Call = "status" }],
            ImportModules = unchanged.Length == 0 ? [] : [unchanged],
        };
        var clock = new WasmFunctionImport("cm32p2|wasi:clocks/system-clock@0.3", "now");
        var request = new JavaScriptHostRequest(interop, unchanged.Length == 0 ? [clock] : [clock, new(unchanged, "f")], "")
        {
            ServedInterfaces = served.Length == 0 ? [] : [new(served, null)],
        };

        var code = Assert.IsType<string>(HostProgramGeneratorFactory.Create().Generate(request, "./js").Source);

        Assert.Contains($"\n  createModules: {expected},\n", code, StringComparison.Ordinal);
        Assert.Equal(expected == "createProgramModules", code.Contains("/host-program-modules.mjs\"", StringComparison.Ordinal));
        Assert.Equal(expected == "createNoModules", code.Contains("/host-no-modules.mjs\"", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, 4, "")]
    [InlineData(true, 4, "relaxedSimd")]
    [InlineData(false, 8, "memory64")]
    [InlineData(true, 8, "relaxedSimd, memory64")]
    public void AProgramNamesOnlyTheBrowserFeaturesItWasBuiltWith(bool relaxedSimd, int referenceSize, string expected)
    {
        var interop = Empty with { TargetLayout = new(referenceSize, 8, 12, 8, 16, 0, referenceSize) };
        var request = new JavaScriptHostRequest(interop, [], "") { RelaxedSimd = relaxedSimd };

        var code = new HostProgramWriterFactory(new HostWasiFunctionWriter(), HostCallees.Create()).Create(interop, "./js").Write(request);

        Assert.Contains($"\n  browserFeatures: [{expected}],\n", code, StringComparison.Ordinal);
        Assert.Equal(expected.Length != 0, code.Contains("browser-features.mjs", StringComparison.Ordinal));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var callees = HostCallees.Create();
        var imports = new HostImportTableWriter(callees, new EchoImports());
        var exports = new HostExportTableWriter(new EchoExports());
        var helpers = new HostHelperImportWriter(".");
        Assert.Throws<ArgumentNullException>(() => callees.Write(null!));
        Assert.Throws<ArgumentNullException>(() => new ServiceHostCalleeWriter(HostServices.All).Write(null!));
        Assert.Throws<ArgumentNullException>(() => new GlobalHostCalleeWriter().Write(null!));
        Assert.Throws<ArgumentNullException>(() => new ServiceHostCalleeWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeHostCalleeWriter(null!));
        Assert.Throws<ArgumentNullException>("callees", () => new HostProgramWriterFactory(new HostWasiFunctionWriter(), null!));
        Assert.Throws<ArgumentNullException>(() => new UnsupportedHostServiceFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new UnsupportedHostServiceFinder(callees).Find(null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeHostImportWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new CompositeHostExportWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new HostImportTableWriter(null!, new EchoImports()));
        Assert.Throws<ArgumentNullException>(() => new HostImportTableWriter(callees, null!));
        Assert.Throws<ArgumentNullException>(() => imports.Write(null!));
        Assert.Throws<ArgumentNullException>(() => new HostExportTableWriter(null!));
        Assert.Throws<ArgumentNullException>(() => exports.Write(null!));
        Assert.Throws<ArgumentNullException>(() => new HostHelperImportWriter(null!));
        Assert.Throws<ArgumentNullException>(() => helpers.Write(null!));
        var start = new LibraryHostStartWriter();
        Assert.Throws<ArgumentNullException>("start", () => new HostProgramWriter(null!, imports, imports, exports, helpers));
        Assert.Throws<ArgumentNullException>("imports", () => new HostProgramWriter(start, null!, imports, exports, helpers));
        Assert.Throws<ArgumentNullException>("wasi", () => new HostProgramWriter(start, imports, null!, exports, helpers));
        Assert.Throws<ArgumentNullException>("exports", () => new HostProgramWriter(start, imports, imports, null!, helpers));
        Assert.Throws<ArgumentNullException>("helpers", () => new HostProgramWriter(start, imports, imports, exports, null!));
        Assert.Throws<ArgumentNullException>("request", () => new HostProgramWriter(start, imports, imports, exports, helpers).Write(null!));
        Assert.Throws<ArgumentNullException>(() => new HostProgramWriterFactory(new HostWasiFunctionWriter(), HostCallees.Create()).Create(null!, "."));
    }

    private static JavaScriptHostRequest Request(params HostInteropImport[] imports) => new(Empty with { Imports = [.. imports] }, [], "");

    private sealed class EchoImports : IHostImportWriter
    {
        public HostExpression? Write(HostInteropImport import, string callee) => new($"echo({callee})", [new("m.mjs", "echo")]);
    }

    private sealed class EchoExports : IHostExportWriter
    {
        public HostExpression? Write(HostInteropExport exported) => new("echo", [new("m.mjs", "echo")]);
    }
}
