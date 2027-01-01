// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class LookedUpMemberObstacleFinderTests
{
    private static readonly AskedMember s_field = new(MemberLookupKind.Field, "Old"), s_method = new(MemberLookupKind.Method, "Old");
    private static readonly EarlyCutoffRequest s_request = new(EmissionFixtures.Options, EmissionFixtures.Snapshot, null!, StageFixtures.Inputs);

    // The last whole compile or an edit after it may have answered.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneThatWasAskedForIsAnObstacle(bool byAnEdit) => Assert.Equal("Plain.Old was removed, and the app looks for a member by that name",
        Find(byAnEdit ? Kept([], [s_field]) : Kept([s_field], []), new(s_method, "Plain.Older is new"), new(s_field, "Plain.Old was removed")));

    [Fact]
    public void ATypeThatAnAccessorNamesIsOne()
    {
        var type = new AskedMember(MemberLookupKind.Type, "Later");

        Assert.Equal("Later is new, and the app looks for a type by that name", Find(Kept([type], []), new ChangedMember(type, "Later is new")));
    }

    // Of one type, or of any that the running program has.
    [Theory]
    [InlineData("Plain")]
    [InlineData(null)]
    public void AnnotationsThatTheAppAsksForAreOne(string? type)
    {
        var moved = new ChangedMember(new(MemberLookupKind.Annotations, "Plain"), "the annotations of Plain moved");

        Assert.Equal("the annotations of Plain moved, and the app asks a type for them", Find(Kept([new(MemberLookupKind.Annotations, type)], []), moved));
        Assert.Null(Find(Kept([new(MemberLookupKind.Annotations, "Other")], []), moved));
    }

    [Fact]
    public void TheMarkOfAnAssemblyThatTheAppAsksForIsOne()
    {
        var moved = new ChangedMember(new(MemberLookupKind.ExtensionMark, "App"), "App got one");

        Assert.Equal("App got one, and the app asks for the attribute that says so", Find(Kept([new(MemberLookupKind.ExtensionMark, "App")], []), moved));
        Assert.Null(Find(Kept([new(MemberLookupKind.ExtensionMark, "Library")], []), moved));
    }

    [Fact]
    public void AnyMemberOfAKindThatIsListedIsOne()
    {
        var kept = Kept([new(MemberLookupKind.Property, null)], []);

        Assert.Equal("Plain.Size is back, and the app looks for every member of that kind", Find(kept, new(s_field, "Plain.Old is back"), new(new(MemberLookupKind.Property, "Size"), "Plain.Size is back")));
        Assert.Null(Find(kept, new ChangedMember(s_field, "Plain.Old is back")));
    }

    // A method of a field's name is another member, and names have their case.
    [Fact]
    public void AnyOtherIsNone()
    {
        Assert.Null(Find(Kept([s_method], [new(MemberLookupKind.Field, "old")]), new ChangedMember(s_field, "Plain.Old was removed")));
        Assert.Null(Find(Kept([s_field], null)));
    }

    [Fact]
    public void AProgramThatAsksForNoneIsNotRead() => Assert.Null(
        new LookedUpMemberObstacleFinder(EmissionFixtures.Fake<IChangedMemberReader>(static (_, _) => throw new InvalidOperationException())).Find(s_request, Kept([], null), EditedMethodFixtures.Metadata()));

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new LookedUpMemberObstacleFinder(new ChangedMemberReader());

        Assert.Throws<ArgumentNullException>("changed", () => new LookedUpMemberObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find(null!, Kept([], []), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find(s_request, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(s_request, Kept([], []), null!));
    }

    private static string? Find(KeptCompilation kept, params ChangedMember[] changed) =>
        new LookedUpMemberObstacleFinder(EmissionFixtures.Fake<IChangedMemberReader>((_, _) => changed)).Find(s_request, kept, EditedMethodFixtures.Metadata());

    internal static KeptCompilation Kept(ImmutableArray<AskedMember> compiled, ImmutableArray<AskedMember>? byEdits) =>
        new(new([], [], [], []), new("", 96, StageFixtures.Manifest, [], [], null, false, null, null)
        {
            PatchLedger = byEdits is { } edits ? new PatchLedger(0, 0, 1, 11, 20) { AskedMembers = edits } : null,
        }, Plans(Program(Method(0x06000001)) with { AskedMembers = compiled }), new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);
}
