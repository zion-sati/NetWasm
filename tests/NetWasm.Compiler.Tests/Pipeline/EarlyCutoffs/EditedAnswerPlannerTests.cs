// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// The edited methods' own facts answer the queries their emission makes, in front of the last compile's.
public sealed class EditedAnswerPlannerTests
{
    private static readonly MethodInstanceModel Caller = EditedMethodFixtures.Method(0x06000001);
    private static readonly DispatchCallSiteModel Planned =
        new(Caller.CanonicalName, 9, EditedMethodFixtures.Method(0x06000002, isVirtual: true), []);
    private static readonly string KeptKey = $"{Caller.CanonicalName}@00000004";

    [Fact]
    public void EachFactAnswersItsQuery()
    {
        var call = new ManagedCallSite(new(new(Caller.CanonicalName), 3), default, default, null!, null!);
        var test = new TypeTestSiteModel(Caller.CanonicalName, 5, CliTypeIdentity.Named(EditedMethodFixtures.App, "", "Unit", false), []);
        var analysis = EditedMethodFixtures.Analysis(Caller);
        var analyzed = EditedMethodFixtures.Edited([Planned], analysis with { Instructions = analysis.Instructions with { CallSites = [call] } });
        analyzed = analyzed with
        {
            Sites = analyzed.Sites with { TypeTestSites = ImmutableDictionary<string, TypeTestSiteModel>.Empty.Add(test.Key, test) },
        };
        var locations = new UnitLookup<ImmutableArray<StackTraceLocationSymbol>>(true, [new(0, 8)]);

        var answers = Plan(new(analyzed, new([]), Effects()), new(null!,
            ImmutableDictionary<int, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>.Empty.Add(12, locations)));

        Assert.Equal(5, answers.Count);
        Assert.Equal(new UnitLookup<ManagedCallSite>(true, call), answers[(UnitQueryKind.ManagedCallSite, $"{Caller.CanonicalName}@00000003")]);
        Assert.Equal(new UnitLookup<DispatchCallSiteModel>(true, Planned), answers[(UnitQueryKind.DispatchCallSite, Planned.Key)]);
        Assert.Equal(new UnitLookup<TypeTestSiteModel>(true, test), answers[(UnitQueryKind.TypeTestSite, test.Key)]);
        Assert.Equal(new UnitLookup<ManagedByRefMethodEffects>(true, ManagedByRefMethodEffects.Empty),
            answers[(UnitQueryKind.ByRefEffects, Caller.CanonicalName)]);
        Assert.Equal(locations, answers[(UnitQueryKind.StackTraceLocationSymbols, "12")]);
    }

    // Its targets are the last compile's, at the offset the edited body has it now.
    [Fact]
    public void ACallTheFlowDispatchesIsTheLastCompilesAtItsOffsetNow()
    {
        var kept = Planned with { IlOffset = 4, Targets = [new(CliTypeIdentity.Named(EditedMethodFixtures.App, "", "Unit", false), Caller)] };

        var answers = Plan(Facts(), null, (UnitQueryKind.DispatchCallSite, KeptKey, new UnitLookup<DispatchCallSiteModel>(true, kept)));

        Assert.Equal(new UnitLookup<DispatchCallSiteModel>(true, kept with { IlOffset = 9 }),
            answers[(UnitQueryKind.DispatchCallSite, Planned.Key)]);
    }

    [Fact]
    public void AnAddedLiteralAnswersForItsLayout()
    {
        var strings = EditedStrings.None(null) with { Layouts = ImmutableDictionary<string, StringLayout>.Empty.Add("new", new(64, 3, 8)) };

        Assert.True(new EditedAnswerPlanner().Plan(new(EditedMethodFixtures.Edited(), new([]), Effects()), null, strings, EditedMethodFixtures.Last())
            .Holds(out var answers, out _));

        Assert.Equal(new StringLayout(64, 3, 8), answers.ByQuery[(UnitQueryKind.StringLayout, "new")]);
    }

    [Fact]
    public void ACallTheLastCompileDoesNotHaveIsNamed()
    {
        Assert.False(new EditedAnswerPlanner().Plan(Facts(), null, EditedStrings.None(null), EditedMethodFixtures.Last(
            (UnitQueryKind.DispatchCallSite, KeptKey, default(UnitLookup<DispatchCallSiteModel>)))).Holds(out _, out var obstacle));
        Assert.Equal($"the last compile has no call at {KeptKey}", obstacle);
    }

    private static EditedMethodFacts Facts() =>
        new(EditedMethodFixtures.Edited([Planned], EditedMethodFixtures.Analysis(Caller)), new([new(Planned, KeptKey)]), Effects());

    private static EditedByRefEffects Effects() => new(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty
        .Add(Caller.CanonicalName, ManagedByRefMethodEffects.Empty));

    private static Dictionary<(UnitQueryKind Kind, string Key), object> Plan(EditedMethodFacts facts, EarlyCutoffStackTraces? stackTraces,
        params (UnitQueryKind Kind, string Key, object Answer)[] last)
    {
        Assert.True(new EditedAnswerPlanner().Plan(facts, stackTraces, EditedStrings.None(null), EditedMethodFixtures.Last(last))
            .Holds(out var answers, out _));
        return answers.ByQuery;
    }
}
