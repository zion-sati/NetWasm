// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class NewReceiverRoundRunnerTests
{
    private static readonly PatchLedger Ledger = new(0, 0, 1, 11, 20);
    private static readonly CliTypeIdentity Known = Type("Known"), Added = Type("Added"), Second = Type("Second");
    private static readonly MethodInstanceModel Edit = Method(0x06000001), Calls = Method(0x06000002), Declared = Method(0x06000003, isVirtual: true), Answer = Method(0x06000004), Old = Method(0x06000005), Brought = Method(0x06000006), Compares = Method(0x06000007), Field = Method(0x06000008);

    // The code with a case for each type is written again with what the added type answers, and what that makes is looked at too.
    [Fact]
    public void AnAddedTypeBringsTheCodeThatConcernsIt()
    {
        var concerned = new Concerned(new() { [Added] = ([Calls], [Answer, Old]) });
        var answers = new Answers();

        var ran = Run(new() { [Edit.Definition.Key] = [Known, Added], [Answer.Definition.Key] = [Second] }, concerned, answers);

        Assert.Equal([[Edit.Definition.Key, Calls.Definition.Key, Answer.Definition.Key]], RoundFixtures.Names(ran));
        Assert.Equal([new(Answer.Definition.Key)], ran.Added);
        Assert.Equal([Declared], ran.Declarations.Select(static declaration => declaration.Declaration));
        Assert.Equal([[Added], [Added, Second]], concerned.Asked);
        Assert.Equal([Added, Known, Second], answers.Asked.OrderBy(static type => type.FullName));
    }

    // As an instantiation does that the edit calls with the type as its argument.
    [Fact]
    public void ATypeThatOnlyAMethodOfALaterRoundNamesCountsToo()
    {
        var concerned = new Concerned(new() { [Added] = ([Calls], []) });

        var ran = Run(new() { [Edit.Definition.Key] = [Known], [Brought.Definition.Key] = [Added] }, concerned, new(), later: new(Brought.Definition.Key));

        Assert.Equal([[Edit.Definition.Key, Calls.Definition.Key, Brought.Definition.Key]], RoundFixtures.Names(ran));
        Assert.Equal([new(Brought.Definition.Key)], ran.Added);
        Assert.Equal([[Added]], concerned.Asked);
    }

    // The comparison of a struct's fields has no function. It calls the fields' methods, and those may make types of their own.
    [Fact]
    public void AStructThatIsComparedByItsFieldsBringsTheirMethods()
    {
        var concerned = new Concerned(new() { [Added] = ([Calls], [Compares, Old]) });

        var ran = Run(new() { [Edit.Definition.Key] = [Added], [Field.Definition.Key] = [Second] }, concerned, new());

        Assert.Equal([[Edit.Definition.Key, Calls.Definition.Key, Field.Definition.Key]], RoundFixtures.Names(ran));
        Assert.Equal([new(Field.Definition.Key)], ran.Added);
        Assert.Equal([[Added], [Added, Second]], concerned.Asked);
    }

    // The code of a call with the struct as its receiver has the comparison in place, also of a struct that the program has.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void ACallOfAStructsOwnComparisonBringsThemToo(bool isValueType, bool compares, bool brings)
    {
        var site = new ManagedCallSite(default, default, default, compares ? Compares : Old, CliTypeIdentity.Named(App, "", "Held", isValueType));

        var ran = Run([], new([]), new(), calls: new() { [Edit.Definition.Key] = site });

        Assert.Equal(brings ? [Edit.Definition.Key, Field.Definition.Key] : [Edit.Definition.Key], RoundFixtures.Names(ran).Single());
        Assert.Equal(brings ? [new(Field.Definition.Key)] : [], ran.Added);
        Assert.Empty(Run([], new([]), new(), hotReload: false, calls: new() { [Edit.Definition.Key] = site }).Added);
    }

    // A struct that was only in fields has a number, and no code has a case for a box of one.
    [Fact]
    public void ATypeTheProgramHasBringsTheCodeThatConcernsItWithItsFirstObject()
    {
        var concerned = new Concerned(new() { [Second] = ([Calls], [Answer]) });
        var kept = RoundFixtures.Kept(Program(Edit, Calls) with { AllocatedTypes = [Known] }, Ledger);
        kept = kept with { Plans = kept.Plans with { Numbers = ProgramNumbers.None with { Types = ImmutableDictionary<string, TypeNumber>.Empty.Add(Known.CanonicalName, new(1, 1)).Add(Second.CanonicalName, new(2, 2)) } } };
        var runner = new NewReceiverRoundRunner(new Rounds(null), EmissionFixtures.Fake<IAddedTypeReader>(static (_, _) => ImmutableArray<CliTypeIdentity>.Empty), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new Overridden(ChangedOverrides.None), concerned, Answering(), new Members(null));

        Assert.True(runner.Run([new(Edit.Definition.Key)], RoundFixtures.Program with { AllocatedTypes = [Known] }, RoundFixtures.Making(new() { [Edit.Definition.Key] = [Known, Second] }, new Answers()),
            RoundFixtures.Request(), kept, EditedMethodFixtures.Metadata()).Holds(out var ran, out var obstacle), obstacle);

        Assert.Equal([[Edit.Definition.Key, Calls.Definition.Key, Answer.Definition.Key]], RoundFixtures.Names(ran!));
        Assert.Equal([[Second]], concerned.Asked);
    }

    [Fact]
    public void AnEditThatMakesOnlyTypesTheProgramHasIsOneRound()
    {
        var ran = Run(new() { [Edit.Definition.Key] = [Known] }, new([]), new());

        Assert.Equal([[Edit.Definition.Key]], RoundFixtures.Names(ran));
        Assert.Empty(ran.Declarations);
    }

    // The code that picks among the answers is asked for once more than the types are.
    [Fact]
    public void AnOverrideBringsTheCodeThatConcernsItWithoutAnyType()
    {
        var changed = new ChangedOverrides(new HashSet<string> { "Area" }, [Known]);
        var concerned = new Concerned([]);

        var ran = Run(new() { [Edit.Definition.Key] = [Known] }, concerned, new(), changed: changed);

        Assert.Equal([changed], concerned.Overrides);
        Assert.Equal([Declared], ran.Declarations.Select(static declaration => declaration.Declaration));
        Assert.Empty(Run(new() { [Edit.Definition.Key] = [Known] }, new([]), new(), hotReload: false, changed: changed).Declarations);
    }

    // Its cases are of the types the program ever has.
    [Fact]
    public void ABuildWithoutHotReloadTakesNone() =>
        Assert.Empty(Run(new() { [Edit.Definition.Key] = [Added] }, new([]), new(), hotReload: false).Declarations);

    [Fact]
    public void WhatStopsItIsReported()
    {
        Assert.Equal("unread", Blocked(new(null)));
        Assert.Equal("listed", Blocked(new([]), listed: "listed"));
        Assert.EndsWith(" answers a virtual call and has no function of its own", Blocked(new(new() { [Added] = ([], [Answer]) }), appendable: false));
        Assert.False(new NewReceiverRoundRunner(new Stuck(), new Types(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new Overridden(ChangedOverrides.None), new Concerned([]), Answering(), new Members(null)).Run([], RoundFixtures.Program, RoundFixtures.Analysis, RoundFixtures.Request(), RoundFixtures.Kept(),
            EditedMethodFixtures.Metadata()).Holds(out _, out var stuck));
        Assert.Equal("stuck", stuck);
        Assert.False(new NewReceiverRoundRunner(new Stuck(), new Types(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new Overridden(null), new Concerned([]), Answering(), new Members(null)).Run([], RoundFixtures.Program, RoundFixtures.Analysis, RoundFixtures.Request(),
            RoundFixtures.Kept(ledger: Ledger), EditedMethodFixtures.Metadata()).Holds(out _, out var direct));
        Assert.Equal("called directly", direct);
    }

    [Fact]
    public void TheFinderNeedsItsInputs()
    {
        var finder = Answering();
        HashSet<CompiledMethodKey> written = [];

        Assert.Throws<ArgumentNullException>("inPlace", () => new AnsweringMethodFinder(null!, new Appendable(true)));
        Assert.Throws<ArgumentNullException>("appendable", () => new AnsweringMethodFinder(new Comparisons(), null!));
        Assert.Throws<ArgumentNullException>("rounds", () => finder.Find(null!, [], written, RoundFixtures.Request(), RoundFixtures.Kept(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("written", () => finder.Find([], [], null!, RoundFixtures.Request(), RoundFixtures.Kept(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("request", () => finder.Find([], [], written, null!, RoundFixtures.Kept(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("kept", () => finder.Find([], [], written, RoundFixtures.Request(), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find([], [], written, RoundFixtures.Request(), RoundFixtures.Kept(), null!));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var runner = Runner(new([]));
        var (program, analysis, request) = (RoundFixtures.Program, RoundFixtures.Analysis, RoundFixtures.Request());

        Assert.Throws<ArgumentNullException>("rounds", () => new NewReceiverRoundRunner(null!, new Types(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new Overridden(ChangedOverrides.None), new Concerned([]), Answering(), new Members(null)));
        Assert.Throws<ArgumentNullException>("types", () => new NewReceiverRoundRunner(new Stuck(), null!, new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new Overridden(ChangedOverrides.None), new Concerned([]), Answering(), new Members(null)));
        Assert.Throws<ArgumentNullException>("made", () => new NewReceiverRoundRunner(new Stuck(), new Types(), null!, new Overridden(ChangedOverrides.None), new Concerned([]), Answering(), new Members(null)));
        Assert.Throws<ArgumentNullException>("overrides", () => new NewReceiverRoundRunner(new Stuck(), new Types(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), null!, new Concerned([]), Answering(), new Members(null)));
        Assert.Throws<ArgumentNullException>("concerned", () => new NewReceiverRoundRunner(new Stuck(), new Types(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new Overridden(ChangedOverrides.None), null!, Answering(), new Members(null)));
        Assert.Throws<ArgumentNullException>("answering", () => new NewReceiverRoundRunner(new Stuck(), new Types(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new Overridden(ChangedOverrides.None), new Concerned([]), null!, new Members(null)));
        Assert.Throws<ArgumentNullException>("members", () => new NewReceiverRoundRunner(new Stuck(), new Types(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new Overridden(ChangedOverrides.None), new Concerned([]), Answering(), null!));
        Assert.Throws<ArgumentNullException>("program", () => runner.Run([], null!, analysis, request, RoundFixtures.Kept(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("analysis", () => runner.Run([], program, null!, request, RoundFixtures.Kept(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("request", () => runner.Run([], program, analysis, null!, RoundFixtures.Kept(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("kept", () => runner.Run([], program, analysis, request, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => runner.Run([], program, analysis, request, RoundFixtures.Kept(), null!));
    }

    private static AnsweringMethodFinder Answering(bool appendable = true) => new(new Comparisons(), new Appendable(appendable));

    private static NewReceiverRoundRunner Runner(Concerned concerned, bool appendable = true, WrittenMethod? later = null, ChangedOverrides? changed = null, string? listed = null) =>
        new(new Rounds(later), new Types(), new FirstMadeTypeReader(new NullableTypeResolver(), new ProgramItemHasher()), new Overridden(changed ?? ChangedOverrides.None), concerned, Answering(appendable), new Members(listed));

    private static EditRounds Run(Dictionary<EntityKey, CliTypeIdentity[]> made, Concerned concerned, Answers answers, bool hotReload = true, WrittenMethod? later = null,
        Dictionary<EntityKey, ManagedCallSite>? calls = null, ChangedOverrides? changed = null)
    {
        Assert.True(Runner(concerned, later: later, changed: changed).Run([new(Edit.Definition.Key)], RoundFixtures.Program with { AllocatedTypes = [Known] }, RoundFixtures.Making(made, answers, calls), RoundFixtures.Request(),
            RoundFixtures.Kept(Program(Edit, Calls, Old), hotReload ? Ledger : null), EditedMethodFixtures.Metadata()).Holds(out var ran, out _));
        return ran!;
    }

    private static string? Blocked(Concerned concerned, bool appendable = true, string? listed = null)
    {
        Assert.False(Runner(concerned, appendable, listed: listed).Run([new(Edit.Definition.Key)], RoundFixtures.Program, RoundFixtures.Making(new() { [Edit.Definition.Key] = [Added] }, new Answers()),
            RoundFixtures.Request(), RoundFixtures.Kept(Program(Edit), Ledger), EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        return obstacle;
    }

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(App, "", name, isValueType: false);

    // Analyzes what it is given, and then the method that this brings.
    private sealed class Rounds(WrittenMethod? later) : IEditRoundRunner
    {
        public CutoffFinding<EditRounds> Run(ImmutableArray<WrittenMethod> first, EditedProgram program, EditedMethodAnalysis analysis, EarlyCutoffRequest request,
            KeptCompilation kept, ProgramMetadataServices metadata)
        {
            ImmutableArray<WrittenMethod> brought = later is { } method && !first.Contains(method) ? [method] : [];
            EditedMethods[] rounds = [analysis.Methods.Analyze(first, program), .. brought.IsEmpty ? [] : new[] { analysis.Methods.Analyze(brought, program) }];
            return new EditRounds([.. rounds], brought);
        }
    }

    // The program has a number for the one it knows.
    private sealed class Types : IAddedTypeReader
    {
        public ImmutableArray<CliTypeIdentity> Read(IEnumerable<ReachableMethodAnalysis> methods, ProgramNumbers numbers, EarlyCutoffRequest request, ProgramMetadataServices metadata) =>
            [.. methods.SelectMany(static method => method.Instructions.AllocatedTypes).Where(static type => type != Known).Distinct().OrderBy(static type => type.FullName!.Length)];
    }

    private sealed class Overridden(ChangedOverrides? changed) : IChangedOverrideReader
    {
        public CutoffFinding<ChangedOverrides> Read(EditedProgram program, EarlyCutoffRequest request, KeptCompilation kept, ProgramMetadataServices metadata) =>
            changed ?? CutoffFinding<ChangedOverrides>.Blocked("called directly");
    }

    private sealed class Members(string? obstacle) : IMemberExecutionObstacleFinder
    {
        public string? Find(UnitPlans plans, ImmutableArray<CliTypeIdentity> receivers, ChangedOverrides overrides, IAnsweredDeclarationFinder answered, ProgramMetadataServices metadata) => obstacle;
    }

    private sealed class Stuck : IEditRoundRunner
    {
        public CutoffFinding<EditRounds> Run(ImmutableArray<WrittenMethod> first, EditedProgram program, EditedMethodAnalysis analysis, EarlyCutoffRequest request,
            KeptCompilation kept, ProgramMetadataServices metadata) => CutoffFinding<EditRounds>.Blocked("stuck");
    }

    // The methods with a case, and the ones that answer, for each type.
    private sealed class Concerned(Dictionary<CliTypeIdentity, (MethodInstanceModel[] Methods, MethodInstanceModel[] Answers)>? code) : IConcernedCodeFinder
    {
        public List<CliTypeIdentity[]> Asked { get; } = [];

        public List<ChangedOverrides> Overrides { get; } = [];

        public CutoffFinding<ConcernedCode> Find(ImmutableArray<UnitTypeCases> cases, IReadOnlyCollection<CliTypeIdentity> added, ChangedOverrides overrides, IAnsweredDeclarationFinder answered,
            EarlyCutoffRequest request, ProgramMetadataServices metadata)
        {
            Asked.Add([.. added]);
            Overrides.Add(overrides);
            if (code is null) return CutoffFinding<ConcernedCode>.Blocked("unread");
            CliTypeIdentity[] types = [.. new[] { Added, Second }.Where(added.Contains)];
            var found = types.Select(type => code.GetValueOrDefault(type, ([], []))).ToArray();
            return new ConcernedCode([.. found.SelectMany(static one => one.Methods).Select(static method => new WrittenMethod(method.Definition.Key))], [Declared],
                [new(Declared, [.. found.SelectMany(static one => one.Answers).Select(static method => new DispatchTargetModel(method.DeclaringType, method))])], [.. types]);
        }
    }

    private sealed class Answers : IAnsweredDeclarationFinder
    {
        public CliTypeIdentity[] Asked { get; private set; } = [];

        public ImmutableArray<AnsweredDeclaration> Find(IReadOnlyCollection<MethodInstanceModel> declarations, IReadOnlyCollection<CliTypeIdentity> types)
        {
            Asked = [.. types];
            return [.. declarations.Select(static declaration => new AnsweredDeclaration(declaration, []))];
        }
    }

    // Compares is the comparison of a struct with one field, which Field answers for.
    private sealed class Comparisons : IInPlaceAnswerCallReaderFactory, IInPlaceAnswerCallReader
    {
        public IInPlaceAnswerCallReader Create(MetadataCompilationSnapshot program, ProgramMetadataServices metadata) => this;

        public IReadOnlyList<MethodInstanceModel>? Read(DispatchTargetModel answer) => answer.Method == Compares ? [Field] : null;
    }

    private sealed class Appendable(bool appendable) : IAppendableMethodClassifier
    {
        public bool IsAppendable(MethodDefinitionModel method, MethodInstanceModel? constructed, ProgramMetadataServices metadata) => appendable;
    }
}
