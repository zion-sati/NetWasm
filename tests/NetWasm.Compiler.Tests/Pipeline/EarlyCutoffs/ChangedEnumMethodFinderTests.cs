// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ChangedEnumMethodFinderTests
{
    private static readonly WrittenMethod Edited = new(new(App, 0x06000001)), Listing = new(new(App, 0x06000002)), Naming = new(new(App, 0x06000003)), Later = new(new(App, 0x06000004)),
        Other = new(new(App, 0x06000005));

    private static readonly EntityKey Changed = new(App, 0x02000009), Unchanged = new(App, 0x0200000a);

    // Those that the program had and those of earlier edits. An edited one is there already.
    [Fact]
    public void TheCodeThatHoldsTheTablesOfEnumsIsCompiledAgain()
    {
        Assert.True(Finder([Changed]).Find([], Kept(), RoundFixtures.Request(), EditedMethodFixtures.Metadata()).Holds(out var found, out var obstacle), obstacle);

        Assert.Equal([Edited, Listing, Naming, Later], found!);
    }

    [Fact]
    public void WithoutAChangedEnumItIsLeftAsItIs()
    {
        Assert.True(Finder([]).Find([], Kept(), RoundFixtures.Request(), EditedMethodFixtures.Metadata()).Holds(out var found, out _));

        Assert.Equal([Edited], found!);
    }

    [Fact]
    public void ABuildWithoutHotReloadHasTheProgramsOnly()
    {
        Assert.True(Finder([Changed]).Find([], Kept(takesEdits: false), RoundFixtures.Request(), EditedMethodFixtures.Metadata()).Holds(out var found, out _));

        Assert.Equal([Edited, Listing, Naming], found!);
    }

    [Theory]
    [InlineData("absent", null)]
    [InlineData(null, "unread")]
    public void WhatStopsItIsReported(string? absent, string? unread)
    {
        Assert.False(Finder([Changed], absent, unread).Find([], Kept(), RoundFixtures.Request(), EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));

        Assert.Equal(absent ?? unread, obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (edited, enums, removed, held) = (new Running(null), new Enums([]), new RemovedTypeFinderFactory(), new Held(null));

        Assert.Throws<ArgumentNullException>("edited", () => new ChangedEnumMethodFinder(null!, enums, removed, held));
        Assert.Throws<ArgumentNullException>("enums", () => new ChangedEnumMethodFinder(edited, null!, removed, held));
        Assert.Throws<ArgumentNullException>("removed", () => new ChangedEnumMethodFinder(edited, enums, null!, held));
        Assert.Throws<ArgumentNullException>("held", () => new ChangedEnumMethodFinder(edited, enums, removed, null!));
        Assert.Throws<ArgumentNullException>("kept", () => Finder([]).Find([], null!, RoundFixtures.Request(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("request", () => Finder([]).Find([], Kept(), null!, EditedMethodFixtures.Metadata()));
    }

    private static ChangedEnumMethodFinder Finder(EntityKey[] changed, string? absent = null, string? unread = null) =>
        new(new Running(absent), new Enums(changed), new RemovedTypeFinderFactory(), new Held(unread));

    // The other method compares enums, and puts another one into text.
    private static KeptCompilation Kept(bool takesEdits = true) => RoundFixtures.Kept(
        Program() with
        {
            TypeCases = [Cases(UnitTypeCaseReason.EnumTables, Listing, Edited), Cases(UnitTypeCaseReason.EnumTypes, Other, Listing), Cases(UnitTypeCaseReason.DelegateTypes, Other),
                Cases(UnitTypeCaseReason.NamedEnumText, Naming, Listing) with { Enum = Changed }, Cases(UnitTypeCaseReason.NamedEnumText, Other) with { Enum = Unchanged }],
        },
        takesEdits ? new PatchLedger(100, 200, 1, 10, 20)
        {
            TypeCases = [Cases(UnitTypeCaseReason.NamedEnumText, Later) with { Enum = Changed }, Cases(UnitTypeCaseReason.NamedEnumText, Other) with { Enum = Unchanged }, Cases(UnitTypeCaseReason.ValueArrays, Other)],
        } : null);

    private static UnitTypeCases Cases(UnitTypeCaseReason reason, params WrittenMethod[] methods) => new(reason, null, [.. methods.Select(static method => new UnitMethodInstance(method.Definition, []))]);

    private sealed class Running(string? obstacle) : IRunningMethodFinder
    {
        public CutoffFinding<WrittenMethod[]> Find(IReadOnlyCollection<EntityKey> edited, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata) =>
            obstacle is null ? new[] { Edited } : CutoffFinding<WrittenMethod[]>.Blocked(obstacle);
    }

    private sealed class Enums(EntityKey[] changed) : IChangedEnumReader
    {
        public IReadOnlySet<EntityKey> Read(EarlyCutoffRequest request, ProgramMetadataServices metadata) => changed.ToHashSet();
    }

    private sealed class Held(string? obstacle) : IHeldCodeReader
    {
        public CutoffFinding<WrittenMethod[]> Read(IEnumerable<UnitTypeCases> cases, IRemovedTypeFinder removed, MetadataCompilationSnapshot program, ProgramMetadataServices metadata) =>
            obstacle is null ? cases.SelectMany(static held => held.Methods).Select(static method => new WrittenMethod(method.Definition)).ToArray() : CutoffFinding<WrittenMethod[]>.Blocked(obstacle);
    }
}
