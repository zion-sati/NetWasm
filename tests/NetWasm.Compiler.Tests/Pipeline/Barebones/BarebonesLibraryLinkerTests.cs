// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.NativeLibraries;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesLibraryLinkerTests
{
    private static readonly CompilerOptions Options = EmissionFixtures.Options with
    {
        Target = WasmTarget.Wasm64,
        NativeArchives = [("one", "a.a"), ("two", "a.a"), ("three", "b.a")],
    };

    private static readonly WasmModuleEmissionResult Emitted = new([1], 96)
    {
        FunctionTableSize = 3,
        NativeImports = [new("one", "add", [], null), new("two", "add", [], null), new("one", "sum", [], null)],
    };

    private readonly StageCapabilities _capabilities = new();

    // Every archive is searched, because one library may use another the program calls nothing of.
    [Theory]
    [InlineData("obj")]
    [InlineData(null)]
    public void TheModuleLinksWithTheLibrariesItCalls(string? intermediate)
    {
        Assert.Equal([9], Linker().Link(Emitted, Options with { IntermediateOutputPath = intermediate }));

        Assert.Equal([Emitted.NativeImports, Options.NativeArchives, WasmTarget.Wasm64],
            _capabilities.ArgumentsOf<INativeLibraryFunctionValidator>());
        var linked = _capabilities.ArgumentsOf<INativeLibraryLinker>();
        Assert.Same(Emitted.Module, linked[0]);
        var request = Assert.IsType<NativeLibraryLinkRequest>(linked[1]);
        Assert.Equal(["add", "sum"], request.Functions);
        Assert.Equal(["a.a", "b.a"], request.Archives);
        Assert.Equal((96, 3, WasmTarget.Wasm64, intermediate ?? Path.GetTempPath()),
            (request.StaticDataEnd, request.FunctionTableSize, request.Target, request.WorkingDirectory));
    }

    [Fact]
    public void AModuleThatCallsNoLibraryIsLeftAlone()
    {
        var emitted = Emitted with { NativeImports = [] };

        Assert.Same(emitted.Module, Linker().Link(emitted, Options));
        Assert.Empty(_capabilities.Calls);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("emitted", () => Linker().Link(null!, Options));
        Assert.Throws<ArgumentNullException>("options", () => Linker().Link(Emitted, null!));
        Assert.Throws<ArgumentNullException>("functions", () => new BarebonesLibraryLinker(null!, _capabilities.Of<INativeLibraryLinker>()));
        Assert.Throws<ArgumentNullException>("linker",
            () => new BarebonesLibraryLinker(_capabilities.Of<INativeLibraryFunctionValidator>(), null!));
    }

    private BarebonesLibraryLinker Linker() =>
        new(_capabilities.Of<INativeLibraryFunctionValidator>(), _capabilities.Of<INativeLibraryLinker>(new byte[] { 9 }));
}
