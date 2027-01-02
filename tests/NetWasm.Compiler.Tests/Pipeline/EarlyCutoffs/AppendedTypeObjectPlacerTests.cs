// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedTypeObjectPlacerTests
{
    private static readonly TypeDefinitionModel Facade = new(new(new("Library"), 0x02000040), "System", "RuntimeTypeObject", false, [], []);
    private static readonly AppendedType First = new(CliTypeIdentity.Named(App, "", "First", false), 8, []);
    private static readonly AppendedType Second = new(CliTypeIdentity.Named(App, "Some", "Second", true), 9, []);
    private static readonly UnitAnswers WithFacade = Last((UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKeys.Of(Facade.Key), new ObjectLayout(3, 16, [])));

    [Fact]
    public void EachTypeHasItsObjectPastTheData()
    {
        var placed = Place(new(101, 200, 1, 10, 20), WithFacade, First, Second);

        Assert.Equal([104, 120], placed.Added.Select(static type => type.TypeObject!.Value));
        Assert.Equal(136, placed.Ledger.NextAddress);
        Assert.Equal(placed.Added, placed.Ledger.Types);
        var data = Assert.Single(placed.Data);
        Assert.Equal(104, data.Address);
        Assert.Equal([3, 8, 3, 9], new[] { 0, WasmTargetLayout.Wasm32.ObjectHeaderSize, 16, 16 + WasmTargetLayout.Wasm32.ObjectHeaderSize }
            .Select(at => BitConverter.ToInt32(data.Data.AsSpan()[at..])));
        Assert.Equal([new TypeObjectRun(104, 2, 16)], placed.Runs);
        // What typeof of the type asks from now on.
        var answer = Assert.Single(placed.Added[1].Layouts);
        Assert.Equal((UnitQueryKind.TypeObjectAddress, Second.Identity.CanonicalName), (answer.Kind, answer.Key));
        var known = Last().With(new(placed.Added[1].Layouts.ToDictionary(static layout => (layout.Kind, layout.Key), static layout => (ReadOnlyMemory<byte>)layout.Answer)));
        Assert.Equal(120, known.Get<UnitLookup<ProgramNumber>>(answer.Kind, answer.Key).Value.Value);
    }

    // A page may have opened on any build, so it registers those of all edits.
    [Fact]
    public void TheObjectsOfEarlierEditsAreRegisteredAgain()
    {
        var placed = Place(new(160, 200, 1, 10, 20) { Types = [First with { TypeObject = 104 }] }, WithFacade, Second);

        Assert.Equal([new TypeObjectRun(104, 1, 16), new TypeObjectRun(160, 1, 16)], placed.Runs);
        Assert.Equal([104, 160], placed.Ledger.Types.Select(static type => type.TypeObject!.Value));
    }

    [Fact]
    public void AProgramWithoutTypeObjectsGetsNone()
    {
        var placed = Place(new(99, 200, 1, 10, 20), Last(), First);

        Assert.Equal([First], placed.Added);
        Assert.Equal([First], placed.Ledger.Types);
        Assert.Equal(99, placed.Ledger.NextAddress);
        Assert.Empty(placed.Data);
        Assert.Empty(placed.Runs);
    }

    [Theory]
    [InlineData(120, true)]
    [InlineData(119, false)]
    public void TheyMustFitTheRoomForEdits(int end, bool fits)
    {
        Assert.Equal(fits, Placer().Place([First], new(104, end, 1, 10, 20), WithFacade, EmissionFixtures.Snapshot, WasmTarget.Wasm32).Holds(out _, out var full));
        Assert.Equal(fits ? null : "the room for the static data of edits is full", full);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (finders, encoder, runs, ledger) = (StageFixtures.Silent<ITypeFinderFactory>(), new TypeObjectEncoder(), new TypeObjectRunFinder(), new PatchLedger(99, 200, 1, 10, 20));
        Assert.Throws<ArgumentNullException>("finders", () => new AppendedTypeObjectPlacer(null!, encoder, runs));
        Assert.Throws<ArgumentNullException>("encoder", () => new AppendedTypeObjectPlacer(finders, null!, runs));
        Assert.Throws<ArgumentNullException>("runs", () => new AppendedTypeObjectPlacer(finders, encoder, null!));
        Assert.Throws<ArgumentNullException>("ledger", () => Placer().Place([First], null!, WithFacade, EmissionFixtures.Snapshot, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>("last", () => Placer().Place([First], ledger, null!, EmissionFixtures.Snapshot, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>("metadata", () => Placer().Place([First], ledger, WithFacade, null!, WasmTarget.Wasm32));
    }

    private static AppendedTypeObjects Place(PatchLedger ledger, UnitAnswers last, params ImmutableArray<AppendedType> added)
    {
        Assert.True(Placer().Place(added, ledger, last, EmissionFixtures.Snapshot, WasmTarget.Wasm32).Holds(out var placed, out var obstacle), obstacle);
        return placed;
    }

    private static AppendedTypeObjectPlacer Placer() => new(
        EmissionFixtures.Fake<ITypeFinderFactory>((_, _) => EmissionFixtures.Fake<ITypeFinder>((_, _) => Facade)), new TypeObjectEncoder(), new TypeObjectRunFinder());
}
