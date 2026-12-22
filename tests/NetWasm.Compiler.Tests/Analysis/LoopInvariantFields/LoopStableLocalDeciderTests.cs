// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.LoopInvariantFields;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LoopInvariantFields;

public sealed class LoopStableLocalDeciderTests
{
    // Block 0 branches to 1 or 2, both go to 3, the preheader, and 4 is the loop.
    private static readonly DominatorTree Dominators = DominatorTree.FromImmediateDominators(
        [0, 1, 2, 3, 4], new Dictionary<int, int?> { [0] = null, [1] = 0, [2] = 0, [3] = 0, [4] = 3 });

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void TheStoreRunsBeforeTheLoopOnEveryPath(int block, bool expected) => Assert.Equal(expected, Decide(block));

    [Fact]
    public void AStoreThatIsMissingOrNotTheOnlyOneIsNotStable()
    {
        Assert.False(Decide());
        Assert.False(Decide(0, 3));
    }

    [Fact]
    public void TheSitesTheLoopAndItsPreheaderAreRequired()
    {
        var decider = new LoopStableLocalDecider();
        var sites = Sites();

        Assert.Throws<ArgumentNullException>("sites", () => decider.IsStable(0, null!, [], Preheader));
        Assert.Throws<ArgumentNullException>("loop", () => decider.IsStable(0, sites, null!, Preheader));
        Assert.Throws<ArgumentNullException>("preheader", () => decider.IsStable(0, sites, [], null!));
    }

    private static readonly BasicBlock Preheader = new(3, 30, [new(30, 31, CilOperation.Branch, new CilOperand.BranchTarget(40))]);

    private static bool Decide(params int[] blocks) => new LoopStableLocalDecider().IsStable(5, Sites(blocks), [4], Preheader);

    // Local 5 stored once in each of the blocks.
    private static LocalStoreSites Sites(params int[] blocks)
    {
        var stores = blocks.Select(block => new CilInstruction(block, block + 1, CilOperation.StoreLocal, new CilOperand.Index(5))).ToImmutableArray();
        var byLocal = ImmutableDictionary<int, ImmutableArray<CilInstruction>>.Empty;
        return new(stores.IsEmpty ? byLocal : byLocal.Add(5, stores), stores.ToImmutableDictionary(store => store.Offset, store => store.Offset), Dominators);
    }
}
