// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptProgramEditorTests
{
    private static readonly MethodInstanceModel Generic = EditedMethodFixtures.Instantiation(0x06000003);
    private static readonly CliTypeIdentity Unit = Edited.DeclaringType;

    private readonly ReachableProgram _program = Kept((Edited, ["old"]), (Other, ["kept"]), (Generic, ["old"]));

    [Fact]
    public void AnEditedMethodTakesItsPlace()
    {
        var edited = Analyzed(Edited, "new");
        var generic = Analyzed(Generic, "new");

        var program = Edit(_program, new(EditedMethodFixtures.Edited(edited, generic), new([]), None));

        Assert.Equal(_program.Methods.Keys, program.Methods.Keys);
        Assert.Same(edited.Body, program.Methods[Edited.Definition.Key]);
        Assert.Same(_program.Methods[Other.Definition.Key], program.Methods[Other.Definition.Key]);
        Assert.Same(generic.Body, program.ConstructedMethods[Generic.CanonicalName]);
        Assert.Equal(["kept", "new"], program.StringLiterals.Order(StringComparer.Ordinal));
    }

    // The next compile reads the body of one the reductions rewrote from what this one keeps.
    [Fact]
    public void WhetherAnEditedMethodWasRewrittenIsKept()
    {
        var program = _program with { ReducedMethods = [Edited.CanonicalName, Other.CanonicalName] };
        var edited = EditedMethodFixtures.Edited(Analyzed(Edited), Analyzed(Generic)) with { Reduced = [Generic.CanonicalName] };

        Assert.Equal(new[] { Generic.CanonicalName, Other.CanonicalName }.Order(StringComparer.Ordinal),
            Edit(program, new(edited, new([]), None)).ReducedMethods.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AnEditedMethodsCallsAndTypeTestsAreThoseItHasNow()
    {
        var kept = Call(Other, 4);
        var type = new TypeTestSiteModel(Other.CanonicalName, 5, Unit, []);
        var now = Call(Edited, 8);
        var later = Call(Edited, 12);
        var tested = new TypeTestSiteModel(Edited.CanonicalName, 9, Unit, []);
        var program = _program with
        {
            DispatchCallSites = Sites(Call(Edited, 1), Call(Edited, 2), kept),
            TypeTestSites = ImmutableDictionary<string, TypeTestSiteModel>.Empty.Add(type.Key, type).Add("gone", type with { Caller = Edited.CanonicalName }),
        };
        var analyzed = EditedMethodFixtures.Edited(Analyzed(Edited)) with
        {
            Sites = new(ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(later.Key, later).Add(now.Key, now), ImmutableDictionary<string, TypeTestSiteModel>.Empty.Add(tested.Key, tested)),
        };

        var edited = Edit(program, new(analyzed, new([]), None));

        // In the place of those it had.
        Assert.Equal([now.Key, later.Key, kept.Key], edited.DispatchCallSites.Keys);
        Assert.Equal(new[] { type.Key, tested.Key }.Order(), edited.TypeTestSites.Keys.Order());
    }

    [Fact]
    public void ACallTheFlowDispatchesKeepsItsTargetsWhereItIsNow()
    {
        var kept = Call(Edited, 1) with { Targets = [new(Unit, Other)] };
        var planned = Call(Edited, 8);

        var edited = Edit(_program with { DispatchCallSites = Sites(kept) },
            new(EditedMethodFixtures.Edited(Analyzed(Edited)), new([new(planned, kept.Key)]), None));

        var (key, site) = Assert.Single(edited.DispatchCallSites);
        Assert.Equal(planned.Key, key);
        Assert.Equal(kept with { IlOffset = 8 }, site);
    }

    [Fact]
    public void ACallTheLastCompileDidNotHaveIsAnObstacle()
    {
        var edited = new EditedMethodFacts(EditedMethodFixtures.Edited(Analyzed(Edited)), new([new(Call(Edited, 8), "M@00000001")]), None);

        Assert.Equal("the last compile has no call at M@00000001", Obstacle(_program, edited));
    }

    [Fact]
    public void WhetherAStringStaysIsAnObstacleWhereItIsUndecided() =>
        Assert.Equal("the string \"old\" an edit removed is a member's name too", Obstacle(
            _program with { MethodDescriptors = Named(Other with { Definition = Other.Definition with { Name = "old" } }) },
            new(EditedMethodFixtures.Edited(Analyzed(Edited), Analyzed(Generic)), new([]), None)));

    [Fact]
    public void AnEditedMethodsByRefEffectsAndContributionReplaceItsOld()
    {
        var effects = new ManagedByRefMethodEffects([1], [], []);
        var flow = new FlowSiteRecord(8, "Declared");
        var program = _program with
        {
            ManagedByRefEffects = new(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty
                .Add(Edited.CanonicalName, new([0], [], [])).Add(Other.CanonicalName, new([2], [], []))),
        };

        var moved = Call(Edited, 9);
        var analyzed = EditedMethodFixtures.Edited(Analyzed(Edited)) with
        {
            Sites = new(ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add(moved.Key, moved), ImmutableDictionary<string, TypeTestSiteModel>.Empty),
        };

        var edited = Edit(program, new(analyzed, new([]),
            new(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty.Add(Edited.CanonicalName, effects))), flow);

        Assert.Equal([moved.Key], edited.DispatchCallSites.Keys);
        Assert.Same(effects, edited.ManagedByRefEffects.Methods[Edited.CanonicalName]);
        Assert.Equal([2], edited.ManagedByRefEffects.Methods[Other.CanonicalName].WrittenArguments);
        Assert.Equal(new InputFingerprint(7, 7), edited.MethodContributions[Edited.CanonicalName].Fingerprint);
        Assert.Equal(new InputFingerprint(1, 2), edited.MethodContributions[Other.CanonicalName].Fingerprint);
        Assert.Equal(Edited.Definition.Key, edited.MethodContributions[Edited.CanonicalName].Definition);
        Assert.Equal([new FlowSiteRecord(9, Other.CanonicalName)], edited.MethodContributions[Edited.CanonicalName].FlowSites);
        Assert.Equal([flow], edited.MethodContributions[Other.CanonicalName].FlowSites);
    }

    private static EditedByRefEffects None { get; } = new(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty);

    private static DispatchCallSiteModel Call(MethodInstanceModel caller, int offset) => new(caller.CanonicalName, offset, Other, []);

    private static ProgramDictionary<string, DispatchCallSiteModel> Sites(params DispatchCallSiteModel[] sites) =>
        ProgramCollections.Adopt(sites.ToDictionary(static site => site.Key, StringComparer.Ordinal));

    private static ReachableProgram Edit(ReachableProgram program, EditedMethodFacts edited, params FlowSiteRecord[] flow)
    {
        Assert.True(Finding(program, edited, flow).Holds(out var found, out var obstacle), obstacle);
        return found;
    }

    private static string? Obstacle(ReachableProgram program, EditedMethodFacts edited)
    {
        Assert.False(Finding(program, edited).Holds(out _, out var obstacle));
        return obstacle;
    }

    private static CutoffFinding<ReachableProgram> Finding(ReachableProgram program, EditedMethodFacts edited, params FlowSiteRecord[] flow) =>
        new KeptProgramEditor(new KeptStringPlanner()).Edit(program, edited, new[] { Edited, Other }.ToDictionary(static method => method.CanonicalName,
            method => new MethodContributionRecord("App", method.Definition.Key.MetadataToken, new(1, 2)) { FlowSites = [.. flow] }));
}
