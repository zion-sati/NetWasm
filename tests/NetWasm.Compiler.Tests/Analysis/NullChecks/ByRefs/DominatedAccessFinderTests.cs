// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class DominatedAccessFinderTests
{
    // Block 0 branches to 1 or 2, which 1 falls to.
    private static readonly ControlFlowGraph Graph = Flow([Op(CilOperation.LoadArgument, 0),
        Op(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)), Op(CilOperation.Nop), Op(CilOperation.Return)]).Graph;

    private readonly ByRefEvidence _evidence = new();

    [Theory]
    [InlineData(0, 2, true)]
    [InlineData(0, 1, true)]
    [InlineData(1, 2, false)]
    [InlineData(2, 2, false)]
    public void ASlotShownNonNullInAStrictDominatorProvesTheAccess(int shown, int access, bool proven)
    {
        _evidence.ShownNonNull[Local(0)] = [shown];
        _evidence.Unproven.Add((access, 9, [Local(0)]));

        Assert.Equal(proven ? [9] : [], Find(Facts()));
    }

    [Fact]
    public void EveryStoreIsNonNull()
    {
        _evidence.ShownNonNull[Local(0)] = [0];
        _evidence.NonNullStores[Local(0)] = 1;
        _evidence.Unproven.Add((2, 9, [Local(0)]));

        Assert.Equal([9], Find(Facts(stores: new() { [Local(0)] = 1 })));
        Assert.Empty(Find(Facts(stores: new() { [Local(0)] = 2 })));
    }

    [Fact]
    public void EverySlotOfTheAccessIsNonNull()
    {
        _evidence.ShownNonNull[Local(0)] = [0];
        _evidence.Unproven.Add((2, 8, [Local(0), Local(1)]));
        _evidence.Unproven.Add((2, 9, [Local(0)]));

        Assert.Equal([9], Find(Facts()));
    }

    [Fact]
    public void NothingUnprovenOrNothingShownNeedsNoDominators()
    {
        _evidence.Unproven.Add((2, 9, [Local(0)]));
        Assert.Empty(new DominatedAccessFinder(new Unasked()).Find(Graph, Facts(), _evidence));

        _evidence.Unproven.Clear();
        _evidence.ShownNonNull[Local(0)] = [0];
        Assert.Empty(new DominatedAccessFinder(new Unasked()).Find(Graph, Facts(), _evidence));
    }

    [Fact]
    public void AGraphTheFactsAndTheEvidenceAreRequired()
    {
        var finder = new DominatedAccessFinder(new Unasked());

        Assert.Throws<ArgumentNullException>("graph", () => finder.Find(null!, Facts(), _evidence));
        Assert.Throws<ArgumentNullException>("facts", () => finder.Find(Graph, null!, _evidence));
        Assert.Throws<ArgumentNullException>("evidence", () => finder.Find(Graph, Facts(), null!));
    }

    private IEnumerable<int> Find(ByRefMethodFacts facts) =>
        new DominatedAccessFinder(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())).Find(Graph, facts, _evidence);

    private sealed class Unasked : IControlFlowDominanceAnalyzer
    {
        public DominatorTree Analyze(ControlFlowGraph graph, int entry, System.Collections.Immutable.ImmutableHashSet<int> blocks) =>
            throw new InvalidOperationException("No access needs the dominators.");
    }
}
