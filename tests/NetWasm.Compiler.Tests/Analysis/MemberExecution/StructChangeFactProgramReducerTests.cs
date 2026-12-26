// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Tests.Analysis.Contradictions;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

// The interpreter stores no changed struct back in a program whose trees name no member that may change one.
public sealed class StructChangeFactProgramReducerTests
{
    private static readonly ImmutableDictionary<string, CilMethodBody> Answered =
        ImmutableDictionary<string, CilMethodBody>.Empty.Add("asking", null!);

    private readonly Queries _queries = new();
    private readonly Changes _changes = new();
    private readonly RecordingContradictions _contradictions = new();

    private ImmutableDictionary<string, CilMethodBody> Reduce(IProgramFactRecorder? facts = null) =>
        Reducer(facts).Reduce(Program(), ReachabilityRoots.Empty);

    private StructChangeFactProgramReducer Reducer(IProgramFactRecorder? facts = null) =>
        new(_queries, _queries, _changes, facts ?? UnrecordedProgramFacts.Instance, _contradictions);

    [Fact]
    public void TheQueryIsAnsweredFalseWhereNoMemberMayChangeAStruct()
    {
        var facts = new ProgramFactRecorder(null);

        Assert.Same(Answered, Reduce(facts));
        Assert.Equal([false], _queries.Answers);
        Assert.False(facts.Answers.MembersMayChangeStructs);
    }

    [Fact]
    public void TheQueryStaysWhereAMemberMayChangeAStruct()
    {
        var facts = new ProgramFactRecorder(null);
        _changes.MayChangeStructs = true;

        Assert.Empty(Reduce(facts));
        Assert.Empty(_queries.Answers);
        Assert.True(facts.Answers.MembersMayChangeStructs);
    }

    [Fact]
    public void AProgramThatNeverAsksIsLeftAlone()
    {
        var facts = new ProgramFactRecorder(null);
        _queries.Asks = false;

        Assert.Empty(Reduce(facts));
        Assert.Empty(_queries.Answers);
        Assert.True(facts.Answers.MembersMayChangeStructs);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void AnAnalysisHeldToAnAnswerFoldsOnlyWhereThatProgramDid(bool mayChange, int answers)
    {
        Reduce(new ProgramFactRecorder(new ProgramFactAnswers(true, true, mayChange, [])));

        Assert.Equal(answers, _queries.Answers.Count);
    }

    [Fact]
    public void AMemberFoundAfterTheFoldIsRecorded()
    {
        var reducer = Reducer();
        reducer.Reduce(Program(), ReachabilityRoots.Empty);
        _changes.MayChangeStructs = true;

        Assert.Empty(reducer.Reduce(Program(), ReachabilityRoots.Empty));
        Assert.Contains("member belongs to a struct after", Assert.Single(_contradictions.Found), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var facts = UnrecordedProgramFacts.Instance;

        Assert.Throws<ArgumentNullException>("callers", () => new StructChangeFactProgramReducer(null!, _queries, _changes, facts, _contradictions));
        Assert.Throws<ArgumentNullException>("answers", () => new StructChangeFactProgramReducer(_queries, null!, _changes, facts, _contradictions));
        Assert.Throws<ArgumentNullException>("changes", () => new StructChangeFactProgramReducer(_queries, _queries, null!, facts, _contradictions));
        Assert.Throws<ArgumentNullException>("facts", () => new StructChangeFactProgramReducer(_queries, _queries, _changes, null!, _contradictions));
        Assert.Throws<ArgumentNullException>("contradictions", () => new StructChangeFactProgramReducer(_queries, _queries, _changes, facts, null!));
        Assert.Throws<ArgumentNullException>("program", () => Reducer().Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>("roots", () => Reducer().Reduce(Program(), null!));
    }

    private static ReachableProgram Program() => new(null,
        ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.ToProgramDictionary(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);

    private sealed class Queries : IProgramQueryCallFinder, IProgramQueryAnswerer
    {
        public bool Asks { get; set; } = true;

        public List<bool> Answers { get; } = [];

        public ImmutableArray<ManagedMethodBody> Find(ReachableProgram program) => Asks ? [null!] : [];

        public ImmutableDictionary<string, CilMethodBody> Answer(IEnumerable<ManagedMethodBody> callers, bool answer)
        {
            Answers.Add(answer);
            return Answered;
        }
    }

    private sealed class Changes : IStructChangeClassifier
    {
        public bool MayChangeStructs { get; set; }

        public bool MayChange(MemberExecutionPlan plan) => MayChangeStructs;
    }
}
