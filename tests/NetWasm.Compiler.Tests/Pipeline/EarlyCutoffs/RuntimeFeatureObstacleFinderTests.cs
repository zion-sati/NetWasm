// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.UnusedImports;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// Each letter of a body is a feature it names: H the runtime's strong handles, F its value frames.
public sealed class RuntimeFeatureObstacleFinderTests
{
    private const string Handles = NetWasmRuntimeFeatureIds.StrongHandles, Frames = NetWasmRuntimeFeatureIds.ValueFrames;
    private static readonly byte[] Module = [7];
    private static readonly PatchLedger Ledger = new(100, 200, 1, 10, 20);

    [Theory]
    [InlineData("H", "", Handles)]
    [InlineData("H", Frames, Handles)]
    [InlineData("F", "", Frames)]
    [InlineData("HF", "", Handles)]
    [InlineData("F", Frames, null)]
    [InlineData("", "", null)]
    public void TheFirstUseOfWhatTheLastCompileLeftOutIsAnObstacle(string named, string listed, string? missing) =>
        Assert.Equal(missing is null ? null : $"the edit is the first to use {missing} of the runtime, which the last compile left out",
            Find(listed, null, Patch(named), ""));

    [Fact]
    public void AnAddedFunctionCountsAsWell() =>
        Assert.Equal($"the edit is the first to use {Frames} of the runtime, which the last compile left out",
            Find("", null, Patch("") with { Appended = [new([], Body("F"))] }, ""));

    [Theory]
    [InlineData("F", "", "", Frames)]
    [InlineData("HF", "", "", Handles)]
    [InlineData("F", "F", "", null)]
    [InlineData("F", "", "F", null)]
    [InlineData("HF", "", "H", Frames)]
    [InlineData("", "", "", null)]
    public void TheLastUseThatGoesAwayIsAnObstacle(string before, string after, string other, string? gone) =>
        Assert.Equal(gone is null ? null : $"the edit removes the last use of {gone} of the runtime, which a full compile leaves out",
            Find($"{Handles} {Frames}", null, Patch(after), before, other));

    [Fact]
    public void AProgramThatTakesPatchesHasEveryFeature() => Assert.Null(Find($"{Handles} {Frames}", Ledger, Patch(""), "HF"));

    [Fact]
    public void NeedsItsPartsAndArguments()
    {
        var (imports, features, named, functions) = (WasmRuntimeImports.CreateCatalog(), new ImportFeatureReader(), new NamedFeatureReader(new WasmIndexOperandScanner()), new Bodies([]));
        Assert.Throws<ArgumentNullException>("imports", () => new RuntimeFeatureObstacleFinder(null!, features, named, functions));
        Assert.Throws<ArgumentNullException>("importFeatures", () => new RuntimeFeatureObstacleFinder(imports, null!, named, functions));
        Assert.Throws<ArgumentNullException>("named", () => new RuntimeFeatureObstacleFinder(imports, features, null!, functions));
        Assert.Throws<ArgumentNullException>("functions", () => new RuntimeFeatureObstacleFinder(imports, features, named, null!));
        var finder = new RuntimeFeatureObstacleFinder(imports, features, named, functions);
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find(null!, Patch("")));
        Assert.Throws<ArgumentNullException>("patch", () => finder.Find(Kept("", null), null!));
    }

    // The edited function stands between two that the edit leaves as they are.
    private static string? Find(string listed, PatchLedger? ledger, EditedMethodPatch patch, string before, string other = "") => new RuntimeFeatureObstacleFinder(
        WasmRuntimeImports.CreateCatalog(), new ImportFeatureReader(), new NamedFeatureReader(new WasmIndexOperandScanner()), new Bodies([Body(""), Body(before), Body(other)]))
        .Find(Kept(listed, ledger), patch);

    private static EditedMethodPatch Patch(string named) => new(new Dictionary<int, byte[]> { [1] = Body(named) }, new([], []));

    private static KeptCompilation Kept(string listed, PatchLedger? ledger) => new(new(Module, [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = ledger, RuntimeFeatures = [.. listed.Split(' ', StringSplitOptions.RemoveEmptyEntries)] },
        Plans(Program(Method(0x06000001))), new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);

    // No locals, a call of each named feature's function by its number in the program, end.
    private static byte[] Body(string named) =>
        [0x00, .. named.SelectMany(static letter => Call(letter == 'H' ? RuntimeImportSymbol.HandleNew : RuntimeImportSymbol.ValueFrameLeave)), 0x0b];

    private static byte[] Call(RuntimeImportSymbol symbol) =>
        [0x10, checked((byte)WasmRuntimeImports.CreateCatalog().Resolve(symbol, Kept("", null).Plans.Target.RuntimeImportSelection))];

    private sealed class Bodies(byte[][] bodies) : IFunctionBodyReader
    {
        public ImmutableArray<ReadOnlyMemory<byte>> Read(byte[] application)
        {
            Assert.Same(Module, application);
            return [.. bodies.Select(static body => (ReadOnlyMemory<byte>)body)];
        }
    }
}
