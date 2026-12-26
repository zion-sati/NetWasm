// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;

namespace NetWasm.Compiler.ComponentModel.Tests;

public sealed class CommandExportValidatorTests
{
    private static readonly ManagedExecutableEntryPointAbi Main = new(
        ManagedExecutableParameterShape.StringArray, ManagedExecutableReturnShape.ExitCode,
        ManagedExecutableCompletionShape.Synchronous);

    [Theory]
    [InlineData("async-freestanding", "[async-lift]start", false)]
    [InlineData("freestanding", "cm32p2||start", false)]
    [InlineData("freestanding", "cm64p2||start", true)]
    public void AcceptsAWorldFunctionTheModuleExports(string kind, string exported, bool memory64) =>
        Validate([exported], [Function("start", kind)], memory64: memory64);

    [Theory]
    [InlineData("async-freestanding", "cm32p2||start")]
    [InlineData("freestanding", "[async-lift]start")]
    public void RejectsAWorldFunctionTheModuleLacks(string kind, string exported)
    {
        var failure = Assert.Throws<CompilerException>(() => Validate([exported], [Function("start", kind)]));

        Assert.Contains("world 'plugin' exports 'start', which this program does not", failure.Message, StringComparison.Ordinal);
        Assert.Contains("set OutputType to Component", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NamesAnInterfacesFunctionByItsWorldKey()
    {
        var hooks = new WitWorldItem("pkg:api/hooks@1.2.0", 0, null);

        Validate(["[async-lift]pkg:api/hooks@1.2.0#on-start", "cm32p2|pkg:api/hooks@1|stop"], [hooks]);

        var failure = Assert.Throws<CompilerException>(() => Validate(["[async-lift]pkg:api/hooks@1.2.0#on-start"], [hooks]));
        Assert.Contains("exports 'pkg:api/hooks@1.2.0#stop'", failure.Message, StringComparison.Ordinal);
    }

    // The adapter exports these over Main, so the module is not even read.
    [Theory]
    [InlineData("wasi:cli/run@0.3.2")]
    [InlineData("netwasm:diagnostics/command@1.0.0")]
    public void TheAdaptersInterfacesAreNotTheModules(string name) => Validate(null, [new(name, 0, null)]);

    [Fact]
    public void AModuleWithoutMainIsNoCommand() => Validate(null, [Function("start", "freestanding")], command: false);

    [Fact]
    public void MissingArgumentsAreRejected()
    {
        var validator = Validator(null);
        var (request, document, world) = Inputs([], memory64: false, command: true);

        Assert.Throws<ArgumentNullException>("files", () => new CommandExportValidator(null!, new WasmFunctionExportFinder()));
        Assert.Throws<ArgumentNullException>("exports", () => new CommandExportValidator(new Module(null), null!));
        Assert.Throws<ArgumentNullException>("request", () => validator.Validate(null!, document, world));
        Assert.Throws<ArgumentNullException>("document", () => validator.Validate(request, null!, world));
        Assert.Throws<ArgumentNullException>("world", () => validator.Validate(request, document, null!));
    }

    private static void Validate(string[]? exported, WitWorldItem[] items, bool memory64 = false, bool command = true)
    {
        var (request, document, world) = Inputs(items, memory64, command);
        Validator(exported).Validate(request, document, world);
    }

    private static CommandExportValidator Validator(string[]? exported) => new(new Module(exported), new WasmFunctionExportFinder());

    private static (ComponentBuildRequest Request, WitDocument Document, WitWorld World) Inputs(
        WitWorldItem[] items, bool memory64, bool command)
    {
        var world = new WitWorld(0, "plugin", "pkg:api@1.2.0", [], [.. items]);
        var hooks = new WitInterface(0, "hooks", "pkg:api@1.2.0", ImmutableDictionary<string, int>.Empty,
            [Function("on-start", "async-freestanding").Function!, Function("stop", "freestanding").Function!]);
        return (new("application.wasm", "runtime.wasm", "plugin.wit", "plugin", "component.wasm",
            memory64 ? ComponentTarget.Wasm64Wasi02 : ComponentTarget.Wasm32Wasi02,
            new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None), command ? Main : null),
            new([], [hooks], [world], [], "{}"), world);
    }

    private static WitWorldItem Function(string name, string kind) => new(name, null, new(name, [], null, new(kind)));

    // A module with only an export section; none where reading it would be a mistake.
    private sealed class Module(string[]? exported) : IByteFileReader
    {
        public byte[] Read(string path)
        {
            Assert.Equal("application.wasm", path);
            Assert.NotNull(exported);
            return WasmModuleBytes.Module(WasmModuleBytes.Section(7,
                WasmModuleBytes.Vec([.. exported.Select(static name => WasmModuleBytes.Export(name, 0, 0))])));
        }
    }
}
