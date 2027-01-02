// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptStringPlannerTests
{
    private readonly KeptStringPlanner _strings = new();

    [Fact]
    public void AStringTheEditAddsIsTheProgramsToo() =>
        Assert.Equal(["new", "old"], Planned(Kept((Edited, ["old"])), Analyzed(Edited, "old", "new")));

    [Fact]
    public void AStringOnlyTheEditedMethodLoadedGoes() =>
        Assert.Equal(["new"], Planned(Kept((Edited, ["old"])), Analyzed(Edited, "new")));

    [Fact]
    public void AStringAnotherMethodLoadsStays() =>
        Assert.Equal(["new", "old"], Planned(Kept((Edited, ["old"]), (Other, ["old"])), Analyzed(Edited, "new")));

    [Fact]
    public void AStringOfTheProgramNoMethodLoadsStays()
    {
        var program = Kept((Edited, ["old"]));

        Assert.Equal(["new", "resource"], Planned(program with { StringLiterals = program.StringLiterals.Add("resource") }, Analyzed(Edited, "new")));
    }

    [Fact]
    public void ARemovedStringThatIsAMembersNameIsUndecided()
    {
        var program = Kept((Edited, ["M6000002"])) with { MethodDescriptors = Named(Other) };

        Assert.Equal("the string \"M6000002\" an edit removed is a member's name too", Obstacle(program, Analyzed(Edited)));
    }

    [Fact]
    public void ARemovedStringThatIsAFieldsNameIsUndecided()
    {
        FieldInstanceModel field = new(new(new(new("App"), 0x04000001), new(new("App"), 0x02000001), "value", CliValueKind.I4, IsStatic: true),
            Edited.DeclaringType, Edited.DeclaringType);
        var program = Kept((Edited, ["value"])) with { FieldDescriptors = ImmutableDictionary<string, FieldInstanceModel>.Empty.Add("value", field) };

        Assert.Equal("the string \"value\" an edit removed is a member's name too", Obstacle(program, Analyzed(Edited)));
    }

    [Fact]
    public void ARemovedStringAMethodWithATypeComparisonLoadsIsUndecided()
    {
        var program = Kept(Body(Edited, Load("old")), Body(Other, StaticTypeObject, Load("old")));

        Assert.Equal($"{Other.CanonicalName} may load the string \"old\" an edit removed",
            Obstacle(program, Analyzed(Edited)));
    }

    private string[] Planned(ReachableProgram program, ReachableMethodAnalysis edited)
    {
        Assert.True(_strings.Plan(program, EarlyCutoffs.EditedMethodFixtures.Edited(edited)).Holds(out var strings, out _));
        return [.. strings.Order(StringComparer.Ordinal)];
    }

    private string? Obstacle(ReachableProgram program, ReachableMethodAnalysis edited)
    {
        Assert.False(_strings.Plan(program, EarlyCutoffs.EditedMethodFixtures.Edited(edited)).Holds(out _, out var obstacle));
        return obstacle;
    }
}
