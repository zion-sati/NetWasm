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
        NativeArchives = [("one", "a.a"), ("NetWasm.Allocator", "default.a")],
    };

    private static readonly ImmutableArray<(string Library, string Path)> Selected = [("one", "a.a"), ("two", "a.a"), ("three", "b.a")];
    private static readonly ImmutableHashSet<string> ProgramFunctions = ["malloc", "free", "sum"];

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

        Assert.Equal([Options.NativeArchives, ProgramFunctions], _capabilities.ArgumentsOf<IAllocatorSelector>());
        Assert.Equal([Emitted.NativeImports, Selected, WasmTarget.Wasm64], _capabilities.ArgumentsOf<INativeLibraryFunctionValidator>());
        var linked = _capabilities.ArgumentsOf<INativeLibraryLinker>();
        Assert.Same(Emitted.Module, linked[0]);
        var request = Assert.IsType<NativeLibraryLinkRequest>(linked[1]);
        Assert.Equal(["add", "sum"], request.Functions);
        Assert.Equal(["a.a", "b.a"], request.Archives);
        Assert.Empty(request.OwnFunctions);
        Assert.Equal((96, 3, WasmTarget.Wasm64, intermediate ?? Path.GetTempPath()),
            (request.StaticDataEnd, request.FunctionTableSize, request.Target, request.WorkingDirectory));
    }

    // Only the allocator's functions may be the program's own: another library's function of a name the program uses too is the library's.
    [Fact]
    public void TheProgramsOwnAllocatorIsNoLibrarys()
    {
        var sum = new WasmNativeImport("one", "sum", [], null);
        var emitted = Emitted with
        {
            NativeImports = [sum, new("NetWasm.Allocator", "malloc", [], null), new("NetWasm.Allocator", "free", [], null)],
        };

        Linker().Link(emitted, Options);

        Assert.Equal([sum], Assert.IsType<ImmutableArray<WasmNativeImport>>(_capabilities.ArgumentsOf<INativeLibraryFunctionValidator>()[0]));
        var request = Assert.IsType<NativeLibraryLinkRequest>(_capabilities.ArgumentsOf<INativeLibraryLinker>()[1]);
        Assert.Equal(["sum"], request.Functions);
        Assert.Equal(["free", "malloc"], request.OwnFunctions.Order(StringComparer.Ordinal));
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
        var constructor = Assert.Single(typeof(BarebonesLibraryLinker).GetConstructors());
        object[] parts =
        [
            _capabilities.Of<IExportedFunctionNameReader>(), _capabilities.Of<IAllocatorSelector>(),
            _capabilities.Of<INativeLibraryFunctionValidator>(), _capabilities.Of<INativeLibraryLinker>(),
        ];
        for (var index = 0; index < parts.Length; index++)
        {
            var missing = (object?[])parts.Clone();
            missing[index] = null;
            var failure = Assert.Throws<System.Reflection.TargetInvocationException>(() => constructor.Invoke(missing));
            Assert.Equal(constructor.GetParameters()[index].Name, Assert.IsType<ArgumentNullException>(failure.InnerException).ParamName);
        }
    }

    private BarebonesLibraryLinker Linker() => new(
        _capabilities.Of<IExportedFunctionNameReader>(ProgramFunctions),
        _capabilities.Of<IAllocatorSelector>(Selected),
        _capabilities.Of<INativeLibraryFunctionValidator>(),
        _capabilities.Of<INativeLibraryLinker>(new byte[] { 9 }));
}
