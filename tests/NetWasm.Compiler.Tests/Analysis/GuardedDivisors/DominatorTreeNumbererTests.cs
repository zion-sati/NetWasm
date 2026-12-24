// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GuardedDivisors;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.GuardedDivisors.GuardedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GuardedDivisors;

using Code = (CilOperation Operation, CilOperand? Operand);
using Slot = (bool Argument, int Index);

// A block's place in a preorder walk of the dominator tree, and the last place in its subtree: a block dominates exactly the
// blocks numbered from its own place to its last.
public sealed class DominatorTreeNumbererTests
{
    private readonly DominatorTreeNumberer _numberer = new();

    // Block 0 has the two blocks after it as children; the one walked last is the one pushed last.
    [Fact]
    public void ARootAndItsChildrenAreNumberedInAPreorderWalk()
    {
        var graph = Graph(Guarded);

        var numbering = _numberer.Number(graph, Tree(graph));

        Assert.Equal([0], numbering.Roots);
        Assert.Equal([1, 2], Assert.Single(numbering.Children).Value);
        Assert.Equal(0, Assert.Single(numbering.Children).Key);
        Assert.Equal(new Dictionary<int, int> { [0] = 0, [2] = 1, [1] = 2 }, numbering.Enter);
        Assert.Equal(new Dictionary<int, int> { [0] = 2, [2] = 1, [1] = 2 }, numbering.Exit);
    }

    [Fact]
    public void ABlockInAChainDominatesTheOnesAfterIt()
    {
        var graph = Graph([Branch(CilOperation.Branch, 1), Branch(CilOperation.Branch, 2), I(CilOperation.Return)]);

        var numbering = _numberer.Number(graph, Tree(graph));

        Assert.Equal(new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 2 }, numbering.Enter);
        Assert.Equal(new Dictionary<int, int> { [0] = 2, [1] = 2, [2] = 2 }, numbering.Exit);
    }

    [Fact]
    public void ABlockNothingReachesIsNotNumbered()
    {
        var graph = Graph([.. Guarded, Constant(9), I(CilOperation.Return)]);

        var numbering = _numberer.Number(graph, Tree(graph));

        Assert.Equal([0, 1, 2], numbering.Enter.Keys.Order());
        Assert.Equal([0], numbering.Roots);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var graph = Graph(Guarded);

        Assert.Throws<ArgumentNullException>(() => _numberer.Number(null!, Tree(graph)));
        Assert.Throws<ArgumentNullException>(() => _numberer.Number(graph, null!));
    }
}
