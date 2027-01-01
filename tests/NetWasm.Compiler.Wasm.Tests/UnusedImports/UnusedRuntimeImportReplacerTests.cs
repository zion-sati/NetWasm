// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.UnusedImports;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.UnusedImports;

public sealed class UnusedRuntimeImportReplacerTests
{
    private const int HostImport = 1;
    private static readonly WasmFunctionType Type = WasmFunctionType.Create(CliValueKind.Void);
    private static readonly WasmFunctionImport Initialize = Runtime(RuntimeAbi.RuntimeInitialize);

    // The runtime's imports with one of the host's among them.
    private static readonly ImmutableArray<WasmFunctionImport> Imports =
    [
        Runtime(RuntimeAbi.RuntimeRootFrameEnter),
        new("host", RuntimeAbi.RuntimeValueFrameEnter, Type),
        Initialize,
        Runtime(RuntimeAbi.RuntimeValueFrameEnter),
        Runtime(RuntimeAbi.RuntimeValueFrameEnterMapped),
        Runtime(RuntimeAbi.RuntimeValueFrameLeave),
        Runtime(RuntimeAbi.RuntimeValueFrameLeaveMapped),
        Runtime(RuntimeAbi.RuntimeFramesUnwind),
        Runtime(RuntimeAbi.RuntimeHandleNew),
        Runtime(RuntimeAbi.RuntimeHandleGet),
        Runtime(RuntimeAbi.RuntimeHandleRelease),
    ];

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("importFeatures", () => new UnusedRuntimeImportReplacer(null!, new NamedFeatureReader(new WasmIndexOperandScanner())));
        Assert.Throws<ArgumentNullException>("named", () => new UnusedRuntimeImportReplacer(new ImportFeatureReader(), null!));
        Assert.Throws<ArgumentNullException>("functions", () => Replacer().Replace(Imports, null!, []));
        Assert.Throws<ArgumentNullException>("exports", () => Replacer().Replace(Imports, [], null!));
    }

    [Fact]
    public void AnImportNothingNamesBecomesAnotherRuntimeImportAndKeepsItsNumber()
    {
        // Calls of the function that starts the runtime, of the host's import and of the module's own first function.
        var result = Replacer().Replace(Imports, [Calling(2), Calling(HostImport), Calling(Imports.Length)], []);

        Assert.Empty(result.Features);
        Assert.Equal(Imports.Length, result.Imports.Length);
        for (var index = 0; index < Imports.Length; index++)
        {
            // A host calls the release of a handle, so the runtime exports that one for every program.
            var expected = index is >= 3 and <= 9 ? Initialize : Imports[index];
            Assert.Same(expected, result.Imports[index]);
        }
    }

    // One call of any function of a feature needs all of them: the link leaves them out together.
    [Theory]
    [InlineData(3, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(4, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(5, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(6, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(7, NetWasmRuntimeFeatureIds.ValueFrames)]
    [InlineData(8, NetWasmRuntimeFeatureIds.StrongHandles)]
    [InlineData(9, NetWasmRuntimeFeatureIds.StrongHandles)]
    public void OneCallKeepsItsFeatureAndNoOther(int called, string feature)
    {
        var result = Replacer().Replace(Imports, [Calling(2), Calling(called)], []);

        Assert.Equal(feature, Assert.Single(result.Features));
        var valueFrames = feature == NetWasmRuntimeFeatureIds.ValueFrames;
        for (var index = 3; index <= 9; index++)
        {
            Assert.Same(index <= 7 == valueFrames ? Imports[index] : Initialize, result.Imports[index]);
        }
    }

    [Fact]
    public void AFunctionTakenAsAValueKeepsItsFeature()
    {
        // No locals; ref.func 3, drop, end.
        var result = Replacer().Replace(Imports, [Function([0x00, 0xD2, 0x03, 0x1A, 0x0B])], []);

        Assert.Equal(NetWasmRuntimeFeatureIds.ValueFrames, Assert.Single(result.Features));
    }

    [Fact]
    public void ATailCallKeepsItsFeature()
    {
        // No locals; return_call 8, end.
        var result = Replacer().Replace(Imports, [Function([0x00, 0x12, 0x08, 0x0B])], []);

        Assert.Equal(NetWasmRuntimeFeatureIds.StrongHandles, Assert.Single(result.Features));
        Assert.Same(Imports[8], result.Imports[8]);
    }

    [Fact]
    public void AnExportedImportKeepsItsFeature()
    {
        var result = Replacer().Replace(Imports, [], [new("run", Imports.Length), new("make", 8)]);

        Assert.Equal(NetWasmRuntimeFeatureIds.StrongHandles, Assert.Single(result.Features));
        Assert.Same(Imports[8], result.Imports[8]);
    }

    // A memory's number is no function's.
    [Fact]
    public void AnExportedMemoryKeepsNoFeature() =>
        Assert.Empty(Replacer().Replace(Imports, [], [new("memory", 8, WasmExportKind.Memory)]).Features);

    // A constant whose bytes read like a call is none.
    [Fact]
    public void AConstantThatLooksLikeACallKeepsNoFeature() =>
        // No locals; i32.const 0x190 (whose encoding is 0x90 0x03), drop, i32.const 16, drop, end.
        Assert.Empty(Replacer().Replace(Imports, [Function([0x00, 0x41, 0x90, 0x03, 0x1A, 0x41, 0x10, 0x1A, 0x0B])], []).Features);

    [Fact]
    public void FeaturesAreListedInOrderAndTheImportsStayWhereBothAreUsed()
    {
        var result = Replacer().Replace(Imports, [Calling(3), Calling(9)], []);

        Assert.Equal([NetWasmRuntimeFeatureIds.StrongHandles, NetWasmRuntimeFeatureIds.ValueFrames], result.Features.ToArray());
        Assert.Equal(Imports, result.Imports);
    }

    // Enough functions that they are read on several threads, and only the last one calls.
    [Fact]
    public void AModuleOfManyFunctionsKeepsWhatItsLastOneCalls()
    {
        var functions = Enumerable.Repeat(Calling(2), 500).Append(Calling(7)).ToArray();

        Assert.Equal(NetWasmRuntimeFeatureIds.ValueFrames, Assert.Single(Replacer().Replace(Imports, functions, []).Features));
    }

    // A module without the runtime has nothing to replace, and no import to stand in for one.
    [Fact]
    public void AModuleWithoutTheRuntimeStaysAsItIs()
    {
        ImmutableArray<WasmFunctionImport> host = [new("host", RuntimeAbi.RuntimeHandleNew, Type)];

        var result = Replacer().Replace(host, [Calling(0)], []);

        Assert.Equal(host, result.Imports);
        Assert.Empty(result.Features);
    }

    private static UnusedRuntimeImportReplacer Replacer() => new(new ImportFeatureReader(), new NamedFeatureReader(new WasmIndexOperandScanner()));

    private static WasmFunctionImport Runtime(string name) => new(RuntimeAbi.RuntimeModule, name, Type);

    // No locals; the call, end.
    private static WasmFunctionDefinition Calling(int function) => Function([0x00, 0x10, checked((byte)function), 0x0B]);

    private static WasmFunctionDefinition Function(byte[] body) => new("function", Type, body);
}
