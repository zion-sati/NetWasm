// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Tests.Units;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// Method 1 is the program's; 2 calls 3 and 3 calls 2, and neither has a function.
public sealed class EditedMethodCollectorTests
{
    private static readonly MethodInstanceModel Reached = Method(0x06000001);
    private static readonly MethodInstanceModel First = Method(0x06000002);
    private static readonly MethodInstanceModel Second = Method(0x06000003);

    [Fact]
    public void AnEditedMethodBringsTheMethodsItNeedsAndWhatTheseNeed()
    {
        var written = Collect([Reached], new() { [Reached] = [First], [First] = [Second], [Second] = [First] });

        Assert.Equal([Reached, First, Second], written.Analyzed.Methods.Select(static method => method.Method));
        Assert.Equal(written.Analyzed.Methods.Select(static method => method.Body), written.Analyzed.Written);
        Assert.Equal(3, written.Analyzed.Contributions.Count);
        Assert.Equal([First.CanonicalName, Second.CanonicalName], written.Appended.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(new(First.Definition.Key), written.Appended[First.CanonicalName]);
    }

    [Fact]
    public void AnInstantiationIsFoundByItsName()
    {
        var generic = Instantiation(0x06000002);
        var written = Collect([Reached], new() { [Reached] = [generic, First] });

        Assert.Equal([Reached, generic, First], written.Analyzed.Methods.Select(static method => method.Method));
        Assert.Equal(new(generic.Definition.Key, generic.CanonicalName), written.Appended[generic.CanonicalName]);
        Assert.Equal(new(First.Definition.Key), written.Appended[First.CanonicalName]);
    }

    [Fact]
    public void AnEditOfNothingTheProgramRunsWritesNothing()
    {
        var written = Collect([], []);

        Assert.Empty(written.Analyzed.Methods);
        Assert.Empty(written.Appended);
        Assert.Empty(written.Dispatches);
    }

    // Of every round.
    [Fact]
    public void AMethodOnlyAFullCompileDecidesIsPassedOn()
    {
        var needs = new Dictionary<MethodInstanceModel, MethodInstanceModel[]> { [Reached] = [First], [First] = [Second] };

        Assert.Empty(Collect([Reached], needs).Analyzed.Undecided);
        Assert.Equal(["First", "Second"], Collect([Reached], needs, new Analyzers((First, "First"), (Second, "Second"))).Analyzed.Undecided);
    }

    // The last full compile's facts know nothing of what the edits since added.
    [Fact]
    public void AMethodAnEarlierEditAddedIsWrittenAgainAsAppended()
    {
        var written = Collect([First], [], First);

        Assert.Equal([First.CanonicalName], written.Appended.Keys);
        Assert.Equal([First], written.Analyzed.Methods.Select(static method => method.Method));
    }

    // It reads what every round analyzed, and counts the functions of this edit and of earlier ones.
    [Fact]
    public void TheDispatchesTheMethodsNeedAreWrittenWithThem()
    {
        var other = Method(0x06000007);
        var written = Collect([Reached], new() { [Reached] = [First], [First] = [Second] }, other);

        Assert.Equal([Reached.CanonicalName, First.CanonicalName, Second.CanonicalName, other.CanonicalName],
            written.Dispatches.Select(static dispatch => dispatch.Declaration.CanonicalName).Order(StringComparer.Ordinal));
        Assert.Equal(["shared"], written.Analyzed.Sites.DeclarationTargets.Keys);
    }

    // What a static constructor calls is written with it.
    [Fact]
    public void TheStaticConstructorsOfNewTypesAreWrittenOnce()
    {
        Assert.True(new EditedMethodCollector(new Running(), new Types(), new Analyzers(), Needed(new() { [Second] = [First] }, Second), new Overridden(), [new Added(null)], Judge(null), new Dispatches())
            .Collect(Request(), Kept(), [Reached.Definition.Key], EditedMethodFixtures.Metadata()).Holds(out var written, out _));

        Assert.Equal([Reached, Second, First], written.Analyzed.Methods.Select(static method => method.Method), static (one, other) => one.CanonicalName == other.CanonicalName);
        Assert.Equal([First.CanonicalName, Second.CanonicalName], written.Appended.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AnAddedMethodThatRunsUncalledIsAnObstacle()
    {
        Assert.False(new EditedMethodCollector(new Running(), new Types(), new Analyzers(), Needed([]), new Overridden(), [new Added(null), new Added("runs")], Judge(null), new Dispatches()).Collect(Request(), Kept(), [], EditedMethodFixtures.Metadata())
            .Holds(out _, out var obstacle));
        Assert.Equal("runs", obstacle);
    }

    [Fact]
    public void AMethodTheProgramDoesNotHaveIsReported()
    {
        Assert.False(new EditedMethodCollector(new Running("absent"), new Types(), new Analyzers(), Needed([]), new Overridden(), [new Added(null)], Judge(null), new Dispatches())
            .Collect(Request(), Kept(), [Reached.Definition.Key], EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        Assert.Equal("absent", obstacle);
    }

    [Fact]
    public void ATypeTheProgramMayHaveInstancesOfMustBeThere()
    {
        Assert.False(new EditedMethodCollector(new Running(), new Types("gone"), new Analyzers(), Needed([]), new Overridden(), [new Added(null)], Judge(null), new Dispatches())
            .Collect(Request(), Kept(), [Reached.Definition.Key], EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        Assert.Equal("gone", obstacle);
    }

    // The virtual methods that an added type answers.
    [Fact]
    public void TheDispatchesOfAddedTypesAreWrittenToo()
    {
        var declarations = ImmutableArray.Create(new AnsweredDeclaration(Second, []));
        var dispatches = new Dispatches();

        Assert.True(Collector(new Rounds(new([Edited(EditedMethodFixtures.Analysis(Reached))], []) { Declarations = declarations }), dispatches: dispatches)
            .Collect(Request(), Kept(), [Reached.Definition.Key], EditedMethodFixtures.Metadata()).Holds(out _, out _));

        Assert.Equal(declarations, dispatches.Concerned);
    }

    // An override changes what the code that is there calls.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEditOfNoMethodWritesWhatAnOverrideConcerns(bool isOverride)
    {
        var declarations = ImmutableArray.Create(new AnsweredDeclaration(Second, []));

        Assert.True(Collector(new Rounds(new([Edited(EditedMethodFixtures.Analysis(First))], []) { Declarations = declarations }), overrides: isOverride)
            .Collect(Request(), Kept(), [], EditedMethodFixtures.Metadata()).Holds(out var written, out _));

        Assert.Equal(isOverride ? [First] : [], written.Analyzed.Methods.Select(static method => method.Method));
        Assert.Equal(isOverride, !written.Dispatches.IsEmpty);
    }

    // Its module initializer would have to run first.
    [Fact]
    public void TheFirstCodeOfAnAssemblyIsAnObstacle()
    {
        var rounds = new Rounds(new([], [new(First.Definition.Key), new(new(new("Library"), 0x06000001))]));

        Assert.False(Collector(rounds).Collect(Request(), Kept(), [Reached.Definition.Key], EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        Assert.Equal("the edit is the first to use code of Library", obstacle);
    }

    [Fact]
    public void WhatStopsARoundIsReported()
    {
        Assert.False(Collector(new Rounds(null)).Collect(Request(), Kept(), [Reached.Definition.Key], EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        Assert.Equal("stuck", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (rounds, collector) = (Needed([]), Collector(Needed([])));

        Assert.Throws<ArgumentNullException>("request", () => collector.Collect(null!, Kept(), [], EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("kept", () => collector.Collect(Request(), null!, [], EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("edited", () => collector.Collect(Request(), Kept(), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => collector.Collect(Request(), Kept(), [], null!));
        Assert.Throws<ArgumentNullException>("running", () => new EditedMethodCollector(null!, new Types(), new Analyzers(), rounds, new Overridden(), [], Judge(null), new Dispatches()));
        Assert.Throws<ArgumentNullException>("types", () => new EditedMethodCollector(new Running(), null!, new Analyzers(), rounds, new Overridden(), [], Judge(null), new Dispatches()));
        Assert.Throws<ArgumentNullException>("analyzers", () => new EditedMethodCollector(new Running(), new Types(), null!, rounds, new Overridden(), [], Judge(null), new Dispatches()));
        Assert.Throws<ArgumentNullException>("rounds", () => new EditedMethodCollector(new Running(), new Types(), new Analyzers(), null!, new Overridden(), [], Judge(null), new Dispatches()));
        Assert.Throws<ArgumentNullException>("overrides", () => new EditedMethodCollector(new Running(), new Types(), new Analyzers(), rounds, null!, [], Judge(null), new Dispatches()));
        Assert.Throws<ArgumentNullException>("added", () => new EditedMethodCollector(new Running(), new Types(), new Analyzers(), rounds, new Overridden(), null!, Judge(null), new Dispatches()));
        Assert.Throws<ArgumentNullException>("staticConstructors", () => new EditedMethodCollector(new Running(), new Types(), new Analyzers(), rounds, new Overridden(), [], null!, new Dispatches()));
        Assert.Throws<ArgumentNullException>("dispatches", () => new EditedMethodCollector(new Running(), new Types(), new Analyzers(), rounds, new Overridden(), [], Judge(null), null!));
    }

    private static EditedMethodCollector Collector(IEditRoundRunner rounds, Analyzers? analyzers = null, Dispatches? dispatches = null, bool overrides = false) =>
        new(new Running(), new Types(), analyzers ?? new(), rounds, new Overridden(overrides), [new Added(null)], Judge(null), dispatches ?? new());

    private static NeededMethodRoundRunner Needed(Dictionary<MethodInstanceModel, MethodInstanceModel[]> needs, params MethodInstanceModel[] constructors) =>
        new(new Missing(needs), new Initializers(constructors));

    private static WrittenMethods Collect(MethodInstanceModel[] edited, Dictionary<MethodInstanceModel, MethodInstanceModel[]> needs,
        params MethodInstanceModel[] earlier) => Collect(edited, needs, new Analyzers(), earlier);

    private static WrittenMethods Collect(MethodInstanceModel[] edited, Dictionary<MethodInstanceModel, MethodInstanceModel[]> needs,
        Analyzers analyzers, params MethodInstanceModel[] earlier)
    {
        Assert.True(new EditedMethodCollector(new Running(), new Types(), analyzers, Needed(needs), new Overridden(), [new Added(null)], Judge(null), new Dispatches()).Collect(Request(), Kept(earlier),
            [.. edited.Select(static method => method.Definition.Key)], EditedMethodFixtures.Metadata()).Holds(out var written, out _));
        return written!;
    }

    private static EarlyCutoffRequest Request() => new(EmissionFixtures.Options, null!, Preparation(),
        EarlyCutoffFixtures.Observation(CompilationInputs.Empty, CompilationInputs.Empty));

    private static KeptCompilation Kept(params MethodInstanceModel[] earlier) => new(new([], [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null)
        {
            PatchLedger = earlier.Length == 0 ? null : new PatchLedger(0, 0, 1, 11, 20)
            {
                Functions = [.. earlier.Select(static (method, position) => new AppendedFunction(CompiledMethodKey.Of(method), 10 + position))],
            },
        }, new(null!, null!, Program(Reached)), new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);

    // Every edited method has a function.
    private sealed class Running(string? obstacle = null) : IRunningMethodFinder
    {
        public CutoffFinding<WrittenMethod[]> Find(IReadOnlyCollection<EntityKey> edited, KeptCompilation kept, EarlyCutoffRequest request,
            ProgramMetadataServices metadata) => obstacle is null
            ? edited.Select(static key => new WrittenMethod(key)).ToArray()
            : CutoffFinding<WrittenMethod[]>.Blocked(obstacle);
    }

    private sealed class Types(string? obstacle = null) : IRunningTypeReader
    {
        public CutoffFinding<IReadOnlyCollection<CliTypeIdentity>> Read(UnitProgramFacts program, EarlyCutoffRequest request) => obstacle is null
            ? program.AllocatedTypes
            : CutoffFinding<IReadOnlyCollection<CliTypeIdentity>>.Blocked(obstacle);
    }

    private sealed class Analyzers(params (MethodInstanceModel Method, string Name)[] undecided) : IEditedMethodAnalyzerFactory, IEditedMethodAnalyzer
    {
        public EditedMethodAnalysis Create(MetadataCompilationSnapshot metadata, CompilationPreparation preparation, CompilationInputs previous) => new(this, StageFixtures.Silent<IAnsweredDeclarationFinder>());

        public EditedMethods Analyze(IReadOnlyCollection<WrittenMethod> written, EditedProgram program) =>
            Edited([.. written.Select(static method => EditedMethodFixtures.Analysis(method.Constructed ?? Method(method.Definition.MetadataToken)))]) with
            {
                Sites = NoSites with { DeclarationTargets = ImmutableDictionary<string, ImmutableArray<DispatchTargetModel>>.Empty.Add("shared", []) },
                Undecided = [.. undecided.Where(method => written.Any(one => one.Definition == method.Method.Definition.Key)).Select(static method => method.Name)],
            };
    }

    private sealed class Missing(Dictionary<MethodInstanceModel, MethodInstanceModel[]> needs) : IMissingMethodFinder
    {
        public ImmutableArray<WrittenMethod> Find(EditedMethods callers, UnitProgramFacts program,
            IReadOnlySet<InputFingerprint> items, ProgramMetadataServices metadata) => [.. callers.Methods
                .SelectMany(caller => needs.FirstOrDefault(need => need.Key.CanonicalName == caller.Method.CanonicalName).Value ?? [])
                .Select(static method => new WrittenMethod(method.Definition.Key, method.IsConstructed ? method : null))];
    }

    // Every method uses the types of the given static constructors.
    private sealed class Initializers(params MethodInstanceModel[] constructors) : IMissingInitializerFinder
    {
        public ImmutableArray<WrittenMethod> Find(EditedMethods methods, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata) =>
            [.. constructors.Select(static constructor => new WrittenMethod(constructor.Definition.Key))];
    }

    // One for each function.
    private sealed class Overridden(bool hasAny = false) : IChangedVirtualMethodReader
    {
        public ImmutableArray<ChangedVirtualMethod> Read(EarlyCutoffRequest request, ProgramMetadataServices metadata) => hasAny ? [new(First.Definition.Key, "Answer")] : [];
    }

    private sealed class Dispatches : IWrittenDispatchPlanner
    {
        public ImmutableArray<AnsweredDeclaration> Concerned { get; private set; }

        public ImmutableArray<SharedVirtualDispatchPlan> Plan(EditedMethods analyzed, ImmutableArray<AnsweredDeclaration> concerned, IReadOnlySet<InputFingerprint> items,
            WrittenFunctions functions, ProgramMetadataServices metadata)
        {
            Concerned = concerned;
            return [.. analyzed.Methods.Select(static method => method.Method)
                .Concat(functions.Added.Select(static method => Method(method.Definition.MetadataToken))).DistinctBy(static method => method.CanonicalName)
                .Where(functions.Has).Select(static method => new SharedVirtualDispatchPlan(method, []))];
        }
    }

    private sealed class Rounds(EditRounds? ran) : IEditRoundRunner
    {
        public CutoffFinding<EditRounds> Run(ImmutableArray<WrittenMethod> first, EditedProgram program, EditedMethodAnalysis analysis, EarlyCutoffRequest request,
            KeptCompilation kept, ProgramMetadataServices metadata) => ran is null ? CutoffFinding<EditRounds>.Blocked("stuck") : ran;
    }

    // The constructors that earlier edits gave classes are looked at here too: an edit of one's code alone may never reach a whole compile.
    [Fact]
    public void AnEditThatMakesAGivenStaticConstructorDoMoreIsCompiledWhole()
    {
        ImmutableArray<GivenStaticConstructor> given = [new(Reached.Definition.Key, [])];
        var asked = new List<ImmutableArray<GivenStaticConstructor>>();

        var kept = Kept();
        Assert.False(Collector("stores").Collect(Request(), kept with { Facts = kept.Facts with { PatchLedger = new(100, 200, 1, 10, 20) { StaticConstructors = given } } },
            [Reached.Definition.Key], EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        Assert.Equal("stores", obstacle);
        Assert.True(Collector(null).Collect(Request(), kept with { Facts = kept.Facts with { PatchLedger = null } }, [], EditedMethodFixtures.Metadata()).Holds(out _, out _));
        Assert.Equal([given, []], asked);

        EditedMethodCollector Collector(string? found) => new(new Running(), new Types(), new Analyzers(), Needed([]), new Overridden(), [new Added(null)], Judge(found, asked), new Dispatches());
    }

    private static IStaticConstructorObstacleFinder Judge(string? obstacle, List<ImmutableArray<GivenStaticConstructor>>? asked = null) =>
        EmissionFixtures.Fake<IStaticConstructorObstacleFinder>((_, arguments) =>
        {
            asked?.Add((ImmutableArray<GivenStaticConstructor>)arguments[1]!);
            return obstacle;
        });

    private sealed class Added(string? obstacle) : IAddedDefinitionObstacleFinder
    {
        public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata) => obstacle;
    }
}
