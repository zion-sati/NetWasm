// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class ByRefNullCheckPlannerTests
{
    private readonly Actors _actors = new();

    // 0 br 2; 1 ret, which nothing reaches; 2 nop; 3 ret.
    [Fact]
    public void EachReachableBlockIsPlannedFromWhatTheOnesBeforeItLeft()
    {
        var plan = Plan(Flow([Op(CilOperation.Branch, new CilOperand.BranchTarget(2)), Op(CilOperation.Return), Op(CilOperation.Nop), Op(CilOperation.Return)]));

        Assert.Equal(["facts 0,2", "enter 0 after ", "plan 0", "enter 2 after 0:1", "plan 2", "dominated 2"], _actors.Calls);
        Assert.Equal([0, 2, 100], plan.Order());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnArgumentNoCallerPassesNullIsDereferencedAtAStartNothingBranchesTo(bool branched)
    {
        _actors.Facts = ByRefFixture.Facts(nonNullArguments: [1]);
        Plan(Flow([Op(CilOperation.LoadArgument, 0), Op(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(branched ? 0 : 2)), Op(CilOperation.Return)]));

        Assert.Equal(branched ? [] : [Argument(1)], _actors.Dereferenced);
        Assert.Equal(branched ? 0 : 1, _actors.Evidence!.ShownNonNull.Count);
    }

    [Fact]
    public void AFlowIsRequired() =>
        Assert.Throws<ArgumentNullException>("controlFlow", () => new ByRefNullCheckPlanner(_actors, _actors, _actors, _actors, new NonNullSlotRecorder()).Plan(null!));

    private ImmutableHashSet<int> Plan(ValidatedControlFlowGraph flow) => new ByRefNullCheckPlanner(_actors, _actors, _actors, _actors, new NonNullSlotRecorder()).Plan(flow);

    // Each block starts and ends with a stack of its number of planned blocks before it, plus one.
    private sealed class Actors : IByRefMethodFactsReader, IByRefBlockEntryReader, IByRefBlockPlanner, IDominatedAccessFinder
    {
        public ByRefMethodFacts Facts { get; set; } = ByRefFixture.Facts();

        public List<string> Calls { get; } = [];

        public List<Slot> Dereferenced { get; } = [];

        public ByRefEvidence? Evidence { get; private set; }

        public ByRefMethodFacts Read(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> planned)
        {
            Calls.Add($"facts {string.Join(",", planned.Select(block => block.Index))}");
            return Facts;
        }

        public ByRefBlockState Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlyDictionary<int, ByRefBlockExit> exits)
        {
            Calls.Add($"enter {block.Index} after {string.Join(",", exits.Select(exit => $"{exit.Key}:{exit.Value.Stack.Count}"))}");
            return State(Enumerable.Repeat(AddressOrigin.NonNull, exits.Count + 1).ToArray());
        }

        public void Plan(ValidatedControlFlowGraph controlFlow, BasicBlock block, ByRefBlockState state, ByRefMethodFacts facts, ByRefEvidence evidence)
        {
            Assert.Same(Facts, facts);
            Calls.Add($"plan {block.Index}");
            Dereferenced.AddRange(state.Dereferenced);
            evidence.Proven.Add(block.Index);
            Evidence = evidence;
        }

        public IEnumerable<int> Find(ControlFlowGraph graph, ByRefMethodFacts facts, ByRefEvidence evidence)
        {
            Calls.Add($"dominated {evidence.Proven.Count}");
            return [100];
        }
    }
}
