// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.Cuts;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Cuts;

public sealed class StructBoxQueryReducerTests
{
    private static readonly MethodInstanceModel Query = Method(50, "Query", Program, true, Bool, AnyObject);
    private static readonly ManagedMethodBody Asking = Body(Main, [], Op(CilOperation.LoadNull), With(CilOperation.Call, Query),
        Op(CilOperation.Pop), Op(CilOperation.Return));

    // No object, null, another object, a box of a struct that may change, and an object the flow does not know.
    public static TheoryData<string, bool> Reaching => new()
    {
        { "none", false }, { "null", false }, { "object", false }, { "box", true }, { "unknown", true },
    };

    [Theory]
    [MemberData(nameof(Reaching))]
    public void TheAnswerIsWhetherSuchABoxReachesTheQuestion(string reaching, bool answer)
    {
        var steps = new Steps(reaching switch
        {
            "none" => null,
            "null" => ValueSource.Constant(ValueSet.Zero),
            "object" => ValueSource.Object,
            "box" => ValueSource.StructBox,
            _ => ValueSource.Unfollowed,
        }, Asking);

        Assert.Same(Steps.Answered, Reducer(steps).Reduce(ValidationTestData.Program(), ReachabilityRoots.Empty));
        Assert.Equal([answer], steps.Answers);
        Assert.Equal([ValueFlowScope.EnumsBooleansAndNull], steps.Scopes);
    }

    [Fact]
    public void AProgramThatNeverAsksIsNotAnalyzed()
    {
        var steps = new Steps(ValueSource.StructBox);

        Assert.Empty(Reducer(steps).Reduce(ValidationTestData.Program(), ReachabilityRoots.Empty));
        Assert.Empty(steps.Answers);
        Assert.Empty(steps.Scopes);
    }

    private static StructBoxQueryReducer Reducer(Steps steps) => new(steps, steps, steps, steps);

    private sealed class Steps(ValueSource? reaching, params ManagedMethodBody[] asking)
        : IValueFlowRunner, IProgramQueryCallFinder, IProgramQueryCallClassifier, IProgramQueryAnswerer
    {
        public static readonly ImmutableDictionary<string, CilMethodBody> Answered =
            ImmutableDictionary<string, CilMethodBody>.Empty.Add(Main.CanonicalName, Asking.Body);

        public List<bool> Answers { get; } = [];

        public List<ValueFlowScope> Scopes { get; } = [];

        public ValueFlowRuns Run(ReachableProgram program, ReachabilityRoots roots, ImmutableArray<ValueFlowScope> scopes)
        {
            Scopes.AddRange(scopes);
            var graph = new ValueFlowGraph();
            if (reaching is not null) graph.Connect(reaching, ValueNodeKey.Parameter(Query, 0));
            return new([], [new(graph, [])]);
        }

        public ImmutableArray<ManagedMethodBody> Find(ReachableProgram program) => [.. asking];

        public bool Calls(CilInstruction instruction) => instruction.Operation == CilOperation.Call;

        public ImmutableDictionary<string, CilMethodBody> Answer(IEnumerable<ManagedMethodBody> callers, bool answer)
        {
            Assert.Equal(asking, callers);
            Answers.Add(answer);
            return Answered;
        }
    }
}
