// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;

// ldarg.2; brfalse 4 | nop; nop | ret: block 0 dominates blocks 1 and 2, block 1 does not dominate block 2. An access
// left for the dominance pass is proven when another block holding the same access dominates its own: the element
// pairs first, then the dereferences, which skip an access the pair loop already proved.
public sealed class DominatedAccessProverTests
{
    [Fact]
    public void AnAccessDominatedByAnotherBlocksSameAccessIsProven()
    {
        var facts = Facts();
        facts.UnprovenPairs.Add((2, 4, Arg(0), From(Arg(1))));
        facts.PairBlocks[(Arg(0), From(Arg(1)))] = [0, 2];
        facts.UnprovenPairs.Add((1, 3, Arg(0), Constant(2)));
        facts.PairBlocks[(Arg(0), Constant(2))] = [1];
        facts.UnprovenPairs.Add((1, 5, Arg(1), Constant(0)));
        facts.PairBlocks[(Arg(1), Constant(0))] = [1, 2];
        facts.Unproven.Add((2, 4, Arg(0)));
        facts.Unproven.Add((1, 2, Arg(0)));
        facts.Unproven.Add((2, 8, Arg(0)));
        facts.Unproven.Add((2, 9, Arg(1)));
        facts.Unproven.Add((1, 6, Arg(3)));
        facts.AccessedBlocks[Arg(0)] = [0, 1];
        facts.AccessedBlocks[Arg(3)] = [1, 2];

        new DominatedAccessProver(new Counting()).Prove(Diamond(), facts);

        // 4 is proven by its pair, so the dereference at 4 adds nothing; 3 and 5 are dominated by no other block's
        // pair; 9's slot no block accessed; 6's slot only blocks that do not dominate block 1.
        Assert.Equal([4], facts.CheckedAccesses.Order());
        Assert.Equal([2, 8], facts.NonNull.Order());
    }

    [Fact]
    public void NothingLeftForThePassComputesNoDominators()
    {
        var dominance = new Counting();
        var facts = Facts();

        new DominatedAccessProver(dominance).Prove(Diamond(), facts);

        Assert.Equal(0, dominance.Calls);
        Assert.Equal("", Describe(facts));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EitherKindLeftForThePassComputesTheDominatorsOnce(bool pairs)
    {
        var dominance = new Counting();
        var facts = Facts();
        if (pairs)
        {
            facts.UnprovenPairs.Add((1, 3, Arg(0), Constant(2)));
            facts.PairBlocks[(Arg(0), Constant(2))] = [1];
        }
        else
        {
            facts.Unproven.Add((1, 2, Arg(0)));
        }

        new DominatedAccessProver(dominance).Prove(Diamond(), facts);

        Assert.Equal(1, dominance.Calls);
    }

    [Fact]
    public void MissingInputFails()
    {
        var prover = new DominatedAccessProver(new Counting());

        Assert.Throws<ArgumentNullException>(() => prover.Prove(null!, Facts()));
        Assert.Throws<ArgumentNullException>(() => prover.Prove(Diamond(), null!));
    }

    private static ControlFlowGraph Diamond() =>
        Graph(Ldarg(2), To(CilOperation.BranchIfFalse, 4), Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Return));

    private sealed class Counting : IControlFlowDominanceAnalyzer
    {
        private readonly ControlFlowDominanceAnalyzer _analyzer = new(new DominatorTreeBuilder());

        public int Calls { get; private set; }

        public DominatorTree Analyze(ControlFlowGraph graph, int entry, ImmutableHashSet<int> blocks)
        {
            Calls++;
            return _analyzer.Analyze(graph, entry, blocks);
        }
    }
}
