// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class NewReceiverRoundRunnerTests
{
    private static readonly PatchLedger Ledger = new(0, 0, 1, 11, 20);
    private static readonly CliTypeIdentity Known = Type("Known"), Added = Type("Added"), Second = Type("Second");
    private static readonly MethodInstanceModel Edit = Method(0x06000001), Calls = Method(0x06000002), Declared = Method(0x06000003, isVirtual: true), Answer = Method(0x06000004), Old = Method(0x06000005), Brought = Method(0x06000006);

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
        Assert.Equal([[Key(Added)], [Key(Added), Key(Second)]], concerned.Asked);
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
        Assert.Equal([[Key(Added)]], concerned.Asked);
    }

    [Fact]
    public void AnEditThatMakesOnlyTypesTheProgramHasIsOneRound()
    {
        var ran = Run(new() { [Edit.Definition.Key] = [Known] }, new([]), new());

        Assert.Equal([[Edit.Definition.Key]], RoundFixtures.Names(ran));
        Assert.Empty(ran.Declarations);
    }

    // Its cases are of the types the program ever has.
    [Fact]
    public void ABuildWithoutHotReloadTakesNone() =>
        Assert.Empty(Run(new() { [Edit.Definition.Key] = [Added] }, new([]), new(), hotReload: false).Declarations);

    [Fact]
    public void WhatStopsItIsReported()
    {
        Assert.Equal("unread", Blocked(new(null)));
        Assert.EndsWith(" answers a virtual call and has no function of its own", Blocked(new(new() { [Added] = ([], [Answer]) }), appendable: false));
        Assert.False(new NewReceiverRoundRunner(new Stuck(), new Types(), new Concerned([]), new Appendable(true)).Run([], RoundFixtures.Program, RoundFixtures.Analysis, RoundFixtures.Request(), RoundFixtures.Kept(),
            EditedMethodFixtures.Metadata()).Holds(out _, out var stuck));
        Assert.Equal("stuck", stuck);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var runner = Runner(new([]));
        var (program, analysis, request) = (RoundFixtures.Program, RoundFixtures.Analysis, RoundFixtures.Request());

        Assert.Throws<ArgumentNullException>("rounds", () => new NewReceiverRoundRunner(null!, new Types(), new Concerned([]), new Appendable(true)));
        Assert.Throws<ArgumentNullException>("types", () => new NewReceiverRoundRunner(new Stuck(), null!, new Concerned([]), new Appendable(true)));
        Assert.Throws<ArgumentNullException>("concerned", () => new NewReceiverRoundRunner(new Stuck(), new Types(), null!, new Appendable(true)));
        Assert.Throws<ArgumentNullException>("appendable", () => new NewReceiverRoundRunner(new Stuck(), new Types(), new Concerned([]), null!));
        Assert.Throws<ArgumentNullException>("program", () => runner.Run([], null!, analysis, request, RoundFixtures.Kept(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("analysis", () => runner.Run([], program, null!, request, RoundFixtures.Kept(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("request", () => runner.Run([], program, analysis, null!, RoundFixtures.Kept(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("kept", () => runner.Run([], program, analysis, request, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => runner.Run([], program, analysis, request, RoundFixtures.Kept(), null!));
    }

    private static NewReceiverRoundRunner Runner(Concerned concerned, bool appendable = true, WrittenMethod? later = null) => new(new Rounds(later), new Types(), concerned, new Appendable(appendable));

    private static EditRounds Run(Dictionary<EntityKey, CliTypeIdentity[]> made, Concerned concerned, Answers answers, bool hotReload = true, WrittenMethod? later = null)
    {
        Assert.True(Runner(concerned, later: later).Run([new(Edit.Definition.Key)], RoundFixtures.Program with { AllocatedTypes = [Known] }, RoundFixtures.Making(made, answers), RoundFixtures.Request(),
            RoundFixtures.Kept(Program(Edit, Calls, Old), hotReload ? Ledger : null), EditedMethodFixtures.Metadata()).Holds(out var ran, out _));
        return ran!;
    }

    private static string? Blocked(Concerned concerned, bool appendable = true)
    {
        Assert.False(Runner(concerned, appendable).Run([new(Edit.Definition.Key)], RoundFixtures.Program, RoundFixtures.Making(new() { [Edit.Definition.Key] = [Added] }, new Answers()),
            RoundFixtures.Request(), RoundFixtures.Kept(Program(Edit), Ledger), EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        return obstacle;
    }

    private static EntityKey Key(CliTypeIdentity type) => new(App, 0x02000000 + type.FullName!.Length);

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
        public ImmutableArray<EntityKey> Read(IEnumerable<ReachableMethodAnalysis> methods, ProgramNumbers numbers, MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata) =>
            [.. methods.SelectMany(static method => method.Instructions.AllocatedTypes).Where(static type => type != Known).Distinct().Select(Key).OrderBy(static type => type.MetadataToken)];
    }

    private sealed class Stuck : IEditRoundRunner
    {
        public CutoffFinding<EditRounds> Run(ImmutableArray<WrittenMethod> first, EditedProgram program, EditedMethodAnalysis analysis, EarlyCutoffRequest request,
            KeptCompilation kept, ProgramMetadataServices metadata) => CutoffFinding<EditRounds>.Blocked("stuck");
    }

    // The methods with a case, and the ones that answer, for each type.
    private sealed class Concerned(Dictionary<CliTypeIdentity, (MethodInstanceModel[] Methods, MethodInstanceModel[] Answers)>? code) : IConcernedCodeFinder
    {
        public List<EntityKey[]> Asked { get; } = [];

        public CutoffFinding<ConcernedCode> Find(ImmutableArray<UnitTypeCases> cases, IReadOnlyCollection<EntityKey> added, IAnsweredDeclarationFinder answered,
            EarlyCutoffRequest request, ProgramMetadataServices metadata)
        {
            Asked.Add([.. added]);
            if (code is null) return CutoffFinding<ConcernedCode>.Blocked("unread");
            CliTypeIdentity[] types = [.. new[] { Added, Second }.Where(type => added.Contains(Key(type)))];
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

    private sealed class Appendable(bool appendable) : IAppendableMethodClassifier
    {
        public bool IsAppendable(MethodDefinitionModel method, MethodInstanceModel? constructed, ProgramMetadataServices metadata) => appendable;
    }
}
