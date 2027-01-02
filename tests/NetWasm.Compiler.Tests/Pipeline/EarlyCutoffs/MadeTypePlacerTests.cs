// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class MadeTypePlacerTests
{
    private static readonly CliTypeIdentity Earlier = CliTypeIdentity.Named(App, "", "Earlier", true), Made = CliTypeIdentity.Named(App, "", "Made", true);
    private static readonly PatchLedger Ledger = new(100, 200, 1, 10, 20) { MadeTypes = [new(Earlier)] };
    private readonly List<object?[]> _placed = [];

    // What is placed after it finds the objects in the program.
    [Fact]
    public void TheProgramHasTheObjectsBeforeTheAddedTypesArePlaced()
    {
        var (request, written, kept) = (RoundFixtures.Request(), Makes(Made), Kept(Ledger));

        Assert.True(Placer().Place(request, kept, written, EditedMethodFixtures.Metadata()).Holds(out var placed, out var obstacle), obstacle);

        Assert.Equal([Made], placed.Plans.Program.AllocatedTypes);
        Assert.Equal([Earlier, Made], placed.Facts.PatchLedger!.MadeTypes.Select(static type => type.Identity));
        // The edit's code asks these answers.
        Assert.False(placed.Units.Answers.Get<bool>(UnitQueryKind.Finalizable, Made.CanonicalName));
        Assert.Same(placed, _placed[0][1]);
        Assert.Equal([request, written], new[] { _placed[0][0], _placed[0][2] });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEditThatMakesNoneAndABuildWithoutHotReloadChangeNothing(bool takesEdits)
    {
        var kept = Kept(takesEdits ? Ledger : null);

        Assert.True(Placer().Place(RoundFixtures.Request(), kept, takesEdits ? Makes() : Makes(Made), EditedMethodFixtures.Metadata()).Holds(out var placed, out _));

        Assert.Same(kept, placed);
    }

    // As a finalizer, which the program would have to run.
    [Fact]
    public void WhatStopsAnAddedTypeStopsIt()
    {
        Assert.False(Placer(new Obstacle(null), new Obstacle("has a finalizer")).Place(RoundFixtures.Request(), Kept(Ledger), Makes(Made), EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));

        Assert.Equal("Made has a finalizer", obstacle);
        Assert.Empty(_placed);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (types, reader, joiner, placer) = (StageFixtures.Silent<IAppendedTypePlacer>(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new MadeTypeJoiner(), Placer());

        Assert.Throws<ArgumentNullException>("types", () => new MadeTypePlacer(null!, reader, [], joiner));
        Assert.Throws<ArgumentNullException>("made", () => new MadeTypePlacer(types, null!, [], joiner));
        Assert.Throws<ArgumentNullException>("obstacles", () => new MadeTypePlacer(types, reader, null!, joiner));
        Assert.Throws<ArgumentNullException>("joiner", () => new MadeTypePlacer(types, reader, [], null!));
        Assert.Throws<ArgumentNullException>("request", () => placer.Place(null!, Kept(Ledger), Makes(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("kept", () => placer.Place(RoundFixtures.Request(), null!, Makes(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("written", () => placer.Place(RoundFixtures.Request(), Kept(Ledger), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => placer.Place(RoundFixtures.Request(), Kept(Ledger), Makes(), null!));
    }

    private MadeTypePlacer Placer(params IAddedTypeObstacleFinder[] obstacles) => new(new Passing(_placed), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), obstacles, new MadeTypeJoiner());

    private static WrittenMethods Makes(params CliTypeIdentity[] types)
    {
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        return Written(Edited(analysis with { Instructions = analysis.Instructions with { AllocatedTypes = [.. types] } }));
    }

    private static KeptCompilation Kept(PatchLedger? ledger) => RoundFixtures.Kept(ledger: ledger) with
    {
        Plans = Plans(Program()) with
        {
            Numbers = ProgramNumbers.None with { Types = ImmutableDictionary<string, TypeNumber>.Empty.Add(Made.CanonicalName, new(3, 3)) },
        },
    };

    private sealed class Passing(List<object?[]> placed) : IAppendedTypePlacer
    {
        public CutoffFinding<KeptCompilation> Place(EarlyCutoffRequest request, KeptCompilation kept, WrittenMethods written, ProgramMetadataServices metadata)
        {
            placed.Add([request, kept, written, metadata]);
            return kept;
        }
    }

    private sealed class Obstacle(string? reason) : IAddedTypeObstacleFinder
    {
        public string? Find(CliTypeIdentity type, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata) => reason is null ? null : $"{type.FullName} {reason}";
    }
}
