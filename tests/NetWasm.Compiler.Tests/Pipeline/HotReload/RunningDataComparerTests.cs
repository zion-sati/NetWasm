// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission.Results;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningDataComparerTests
{
    private static readonly StaticDataKey Field = new(StaticDataKind.StaticField, "f");
    private static readonly StaticDataKey Descriptor = new(StaticDataKind.MethodDescriptor, "d");

    // Equal bytes between two differences end a segment only where they are more than a segment's header takes.
    [Fact]
    public void OnlyTheBytesThatDifferAreWritten()
    {
        byte[] data = [1, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3, 0];

        var changes = Compare([new(4, [.. data])], []);

        Assert.Equal([4, 22], changes.Module.Select(static segment => segment.Address));
        Assert.Equal([data[..9], [3]], changes.Module.Select(static segment => segment.Data.ToArray()));
        Assert.Equal(changes.Module, changes.Patch);
    }

    [Fact]
    public void DataTheRunningProgramHasIsNotWritten()
    {
        var changes = Compare([new(4, [0, 0, 0])], []);

        Assert.Empty(changes.Module);
        Assert.Empty(changes.Patch);
    }

    // The module starts a field at its value, but in the running program it holds what the program stored. What the program
    // knows of its files is of the build it started from, as the files its host gives it are.
    [Theory]
    [InlineData((int)StaticDataKind.StaticField)]
    [InlineData((int)StaticDataKind.SidecarDescriptor)]
    public void WhatIsTheRunningProgramsOwnStaysInIt(int kind)
    {
        var own = new StaticDataKey((StaticDataKind)kind, "");

        var changes = Compare([new(4, [7]), new(8, [8])], [KeyValuePair.Create(own, new StaticDataPlacement(4, 4)),
            KeyValuePair.Create(Descriptor, new StaticDataPlacement(8, 4))], (own, 4), (Descriptor, 8));

        Assert.Equal([4, 8], changes.Module.Select(static segment => segment.Address));
        Assert.Equal([8], changes.Patch.Select(static segment => segment.Address));
        Assert.Equal([4], changes.Own.Select(static segment => segment.Address));
    }

    // A field the edit added, or moved to more room, starts at its value.
    [Theory]
    [InlineData(null)]
    [InlineData(12)]
    public void AFieldInANewPlaceIsWritten(int? before)
    {
        (StaticDataKey, int)[] kept = before is { } address ? [(Field, address)] : [];

        Assert.Equal([4], Compare([new(4, [7])], [KeyValuePair.Create(Field, new StaticDataPlacement(4, 4))], kept)
            .Patch.Select(static segment => segment.Address));
    }

    [Fact]
    public void NeedsItsCollaboratorAndInputs()
    {
        var comparer = new RunningDataComparer(Images(), new DataDifferenceFinder());

        Assert.Throws<ArgumentNullException>("images", () => new RunningDataComparer(null!, new DataDifferenceFinder()));
        Assert.Throws<ArgumentNullException>("differences", () => new RunningDataComparer(Images(), null!));
        Assert.Throws<ArgumentNullException>("running", () => comparer.Compare(null!, Parts([]), []));
        Assert.Throws<ArgumentNullException>("compiled", () => comparer.Compare(Running(), null!, []));
        Assert.Throws<ArgumentNullException>("placements", () => comparer.Compare(Running(), Parts([]), null!));
    }

    private static RunningDataChanges Compare(ImmutableArray<DataSegment> data, KeyValuePair<StaticDataKey, StaticDataPlacement>[] placements,
        params (StaticDataKey Key, int Address)[] kept) => new RunningDataComparer(Images(), new DataDifferenceFinder()).Compare(Running(kept), Parts(data), placements);

    private static IStaticImageReader Images() => EmissionFixtures.Fake<IStaticImageReader>(static (_, arguments) => new byte[(int)arguments[1]!]);

    private static RunningProgram Running(params (StaticDataKey Key, int Address)[] kept) => new([], "running", new()
    {
        EndAddress = 64,
        StaticData = kept.ToImmutableDictionary(static data => data.Key, static data => new StaticDataPlacement(data.Address, 4)),
    }, UnitKeptLayouts.None, []);

    private static ModuleParts Parts(ImmutableArray<DataSegment> data) => new([], data, [], 32);
}
