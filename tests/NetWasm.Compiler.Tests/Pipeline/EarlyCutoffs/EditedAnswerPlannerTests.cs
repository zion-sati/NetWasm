// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// The edited methods' own facts answer the queries their emission makes, in front of the last compile's.
public sealed class EditedAnswerPlannerTests
{
    private static readonly MethodInstanceModel Caller = EditedMethodFixtures.Method(0x06000001);
    private static readonly DispatchCallSiteModel Planned =
        new(Caller.CanonicalName, 9, EditedMethodFixtures.Method(0x06000002, isVirtual: true), []);
    private static readonly UnitProgramFacts Program = EditedMethodFixtures.Program();
    private static readonly ProgramMetadataServices NoMethods = EditedMethodFixtures.Metadata();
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

        var answers = Plan(new(analyzed, new([]), Effects()), new(
            ImmutableDictionary<TracedMethod, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>.Empty.Add(new(default, "Instance", new(ProgramNumberKind.TracedMethod, 12)), locations)));

        Assert.Equal(5, answers.Count);
        Assert.Equal(new UnitLookup<ManagedCallSite>(true, call), answers[(UnitQueryKind.ManagedCallSite, $"{Caller.CanonicalName}@00000003")]);
        Assert.Equal(new UnitLookup<DispatchCallSiteModel>(true, Planned), answers[(UnitQueryKind.DispatchCallSite, Planned.Key)]);
        Assert.Equal(new UnitLookup<TypeTestSiteModel>(true, test), answers[(UnitQueryKind.TypeTestSite, test.Key)]);
        Assert.Equal(new UnitLookup<ManagedByRefMethodEffects>(true, ManagedByRefMethodEffects.Empty),
            answers[(UnitQueryKind.ByRefEffects, Caller.CanonicalName)]);
        Assert.Equal(locations, answers[(UnitQueryKind.StackTraceLocationSymbols, "c:Instance")]);
    }

    // Its targets are the last compile's, at the offset the edited body has it now.
    [Fact]
    public void ACallTheFlowDispatchesIsTheLastCompilesAtItsOffsetNow()
    {
        var kept = Planned with { IlOffset = 4, PreciseTargets = true, Targets = [new(CliTypeIdentity.Named(EditedMethodFixtures.App, "", "Unit", false), Caller)] };

        var answers = Plan(Facts(), null, (UnitQueryKind.DispatchCallSite, KeptKey, new UnitLookup<DispatchCallSiteModel>(true, kept)));

        Assert.Equal(new UnitLookup<DispatchCallSiteModel>(true, kept with { IlOffset = 9 }),
            answers[(UnitQueryKind.DispatchCallSite, Planned.Key)]);
    }

    [Fact]
    public void AddedStaticDataAnswersForItsLayout()
    {
        var field = new EntityKey(EditedMethodFixtures.App, 0x04000007);
        var data = EditedStaticData.None with
        {
            Strings = ImmutableDictionary<string, StringLayout>.Empty.Add("new", new(64, 3, 8)),
            Fields = EditedStaticData.None.Fields.Add((UnitQueryKind.StaticFieldOfDefinition, UnitQueryKeys.Of(field)), new(80)).Add((UnitQueryKind.StaticField, "Each<int>::One"), new(84)),
            ConstantTypes = ImmutableDictionary<string, ValueLayout>.Empty.Add("Bytes", new(CliTypeIdentity.Named(EditedMethodFixtures.App, "", "Bytes", true), 9, 1, [])),
            TypeObjects = ImmutableDictionary<string, ProgramNumber>.Empty.Add("Shape", new(ProgramNumberKind.TypeObject, 96)),
        };

        Assert.True(Planner().Plan(new(EditedMethodFixtures.Edited(), new([]), Effects()), Program, NoMethods, null, data, EditedMethodFixtures.Last())
            .Holds(out var answers, out _));

        Assert.Equal(new StringLayout(64, 3, 8), answers.ByQuery[(UnitQueryKind.StringLayout, "new")]);
        Assert.Equal(new StaticFieldLayout(80), answers.ByQuery[(UnitQueryKind.StaticFieldOfDefinition, UnitQueryKeys.Of(field))]);
        Assert.Equal(new StaticFieldLayout(84), answers.ByQuery[(UnitQueryKind.StaticField, "Each<int>::One")]);
        Assert.Equal(data.ConstantTypes["Bytes"], answers.ByQuery[(UnitQueryKind.ValueLayout, "Bytes")]);
        Assert.Equal(new UnitLookup<ProgramNumber>(true, new(ProgramNumberKind.TypeObject, 96)), answers.ByQuery[(UnitQueryKind.TypeObjectAddress, "Shape")]);
    }

    [Fact]
    public void ACallTheLastCompileDoesNotHaveIsNamed()
    {
        Assert.False(Planner().Plan(Facts(), Program, NoMethods, null, EditedStaticData.None, EditedMethodFixtures.Last(
            (UnitQueryKind.DispatchCallSite, KeptKey, default(UnitLookup<DispatchCallSiteModel>)))).Holds(out _, out var obstacle));
        Assert.Equal($"the last compile has no call at {KeptKey}", obstacle);
    }

    // Code that may call a method the last compile did not is answered as if the method did anything it may.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ACalleeTheLastCompileAskedNothingOfIsAnsweredFor(bool allocating, bool effects)
    {
        var callee = EditedMethodFixtures.Method(0x06000003);
        var assumed = new ManagedByRefMethodEffects([0], [1], [2]);
        var program = Program with
        {
            DirectMethods = new Dictionary<EntityKey, string> { [callee.Definition.Key] = callee.CanonicalName },
            ByRefEffects = new Dictionary<string, ManagedByRefMethodEffects> { [callee.CanonicalName] = assumed },
        };
        var last = new List<(UnitQueryKind Kind, string Key, object Answer)>();
        if (!allocating) last.Add((UnitQueryKind.AllocatingMethod, UnitQueryKeys.Of(callee.Definition.Key), false));
        if (!effects) last.Add((UnitQueryKind.ByRefEffects, callee.CanonicalName, default(UnitLookup<ManagedByRefMethodEffects>)));

        var answers = CallAnswers(EditedMethodFixtures.Analysis(Caller) with { Items = [new(1, 1)] }, program, [callee], last);

        Assert.Equal((allocating ? 1 : 0) + (effects ? 1 : 0), answers.Count);
        if (allocating) Assert.Equal(true, answers[(UnitQueryKind.AllocatingMethod, UnitQueryKeys.Of(callee.Definition.Key))]);
        if (effects)
        {
            Assert.Equal(new UnitLookup<ManagedByRefMethodEffects>(true, assumed),
                answers[(UnitQueryKind.ByRefEffects, callee.CanonicalName)]);
        }
    }

    // The compiler writes its code in its place, so it has no function that says what it does.
    [Fact]
    public void ACallWithoutAFunctionMayCollect()
    {
        var (callee, instantiation) = (EditedMethodFixtures.Method(0x06000003), EditedMethodFixtures.Instantiation(0x06000004));

        var answers = CallAnswers(EditedMethodFixtures.Analysis(Caller) with { Items = [new(1, 1)] }, Program, [callee, instantiation], []);

        Assert.Equal(true, answers[(UnitQueryKind.AllocatingMethod, UnitQueryKeys.Of(callee.Definition.Key))]);
        Assert.Equal(true, answers[(UnitQueryKind.AllocatingConstructedMethod, instantiation.CanonicalName)]);
        Assert.Equal(default(UnitLookup<ManagedByRefMethodEffects>), answers[(UnitQueryKind.ByRefEffects, instantiation.CanonicalName)]);
        Assert.Equal(3, answers.Count);
    }

    // Only a hot-reload build's edit calls new methods.
    [Fact]
    public void OnlyCallsAnEditMayAddAreAnsweredFor()
    {
        var callee = EditedMethodFixtures.Method(0x06000003);

        Assert.Empty(CallAnswers(EditedMethodFixtures.Analysis(Caller), EditedMethodFixtures.Program(callee), [callee], []));
    }

    [Fact]
    public void AnAppendedMethodAnswersForItsSymbol()
    {
        var hidden = EditedMethodFixtures.Method(0x06000003).Definition.Key;
        var shown = Caller.Definition.Key;

        var answers = Plan(new(EditedMethodFixtures.Edited(), new([]), Effects()), new(ImmutableDictionary<TracedMethod, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>.Empty)
        { AppendedMethods = ImmutableDictionary<CompiledMethodKey, int?>.Empty.Add(new(hidden), null).Add(new(shown), 9).Add(new(hidden, "Unit::M<Unit>"), 11) });

        Assert.Equal(new UnitLookup<int>(true, 9), answers[(UnitQueryKind.StackTraceDirectMethodId, UnitQueryKeys.Of(shown))]);
        Assert.Equal(new UnitLookup<int>(false, 0), answers[(UnitQueryKind.StackTraceDirectMethodId, UnitQueryKeys.Of(hidden))]);
        Assert.Equal(new UnitLookup<int>(true, 11), answers[(UnitQueryKind.StackTraceConstructedMethodId, "Unit::M<Unit>")]);
    }

    [Fact]
    public void ACalledInstantiationIsAnsweredForByItsName()
    {
        var callee = EditedMethodFixtures.Instantiation(0x06000003);

        var answers = CallAnswers(EditedMethodFixtures.Analysis(Caller) with { Items = [new(1, 1)] }, EditedMethodFixtures.Program(callee), [callee], []);

        Assert.Equal(true, answers[(UnitQueryKind.AllocatingConstructedMethod, callee.CanonicalName)]);
        Assert.True(answers.ContainsKey((UnitQueryKind.ByRefEffects, callee.CanonicalName)));
        Assert.Equal(2, answers.Count);
    }

    [Fact]
    public void AnInstantiationIsNotShownWithoutStackTraces()
    {
        var generic = EditedMethodFixtures.Instantiation(0x06000003);

        var answers = Plan(new(EditedMethodFixtures.Edited(EditedMethodFixtures.Analysis(generic)), new([]), Effects()), null);

        Assert.Equal(new UnitLookup<int>(false, 0), answers[(UnitQueryKind.StackTraceConstructedMethodId, generic.CanonicalName)]);
    }

    [Fact]
    public void NeedsWhatItReads()
    {
        var facts = new EditedMethodFacts(EditedMethodFixtures.Edited(), new([]), Effects());
        var data = EditedStaticData.None;
        var last = EditedMethodFixtures.Last();

        Assert.Throws<ArgumentNullException>("calls", () => new EditedAnswerPlanner(null!));
        Assert.Throws<ArgumentNullException>("facts", () => Planner().Plan(null!, Program, NoMethods, null, data, last));
        Assert.Throws<ArgumentNullException>("program", () => Planner().Plan(facts, null!, NoMethods, null, data, last));
        Assert.Throws<ArgumentNullException>("metadata", () => Planner().Plan(facts, Program, null!, null, data, last));
        Assert.Throws<ArgumentNullException>("data", () => Planner().Plan(facts, Program, NoMethods, null, null!, last));
        Assert.Throws<ArgumentNullException>("last", () => Planner().Plan(facts, Program, NoMethods, null, data, null!));
    }

    private static Dictionary<(UnitQueryKind Kind, string Key), object> CallAnswers(ReachableMethodAnalysis caller, UnitProgramFacts program,
        MethodInstanceModel[] callees, IEnumerable<(UnitQueryKind Kind, string Key, object Answer)> last)
    {
        Assert.True(Planner(callees).Plan(new(EditedMethodFixtures.Edited(caller), new([]), Effects() with { ByMethod = ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty }),
            program, NoMethods, null, EditedStaticData.None, EditedMethodFixtures.Last([.. last])).Holds(out var answers, out _));
        // A program without stack traces shows no method.
        Assert.True(answers.ByQuery.Remove((UnitQueryKind.StackTraceDirectMethodId, UnitQueryKeys.Of(Caller.Definition.Key)), out var shown));
        Assert.Equal(new UnitLookup<int>(false, 0), shown);
        return answers.ByQuery;
    }

    private static EditedAnswerPlanner Planner(params MethodInstanceModel[] callees) => new(new EditedMethodFixtures.CalledMethods(callees));

    private static EditedMethodFacts Facts() =>
        new(EditedMethodFixtures.Edited([Planned], EditedMethodFixtures.Analysis(Caller)), new([new(Planned, KeptKey)]), Effects());

    private static EditedByRefEffects Effects() => new(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty
        .Add(Caller.CanonicalName, ManagedByRefMethodEffects.Empty));

    private static Dictionary<(UnitQueryKind Kind, string Key), object> Plan(EditedMethodFacts facts, EarlyCutoffStackTraces? stackTraces,
        params (UnitQueryKind Kind, string Key, object Answer)[] last)
    {
        Assert.True(Planner().Plan(facts, Program, NoMethods, stackTraces, EditedStaticData.None, EditedMethodFixtures.Last(last))
            .Holds(out var answers, out _));
        return answers.ByQuery;
    }
}
