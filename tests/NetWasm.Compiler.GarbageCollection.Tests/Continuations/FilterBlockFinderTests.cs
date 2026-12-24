// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Continuations;
using static NetWasm.Compiler.GarbageCollection.Tests.Continuations.ContinuationFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.Continuations;

// The blocks of each filter.
public sealed class FilterBlockFinderTests
{
    private readonly FilterBlockFinder _finder = new();

    [Fact]
    public void FindsTheBlocksFromTheFilterToItsHandlerInTheOrderGiven()
    {
        var method = Branching();

        var blocks = _finder.Find(method.Body.ExceptionRegions, Blocks(method, 9, 6, 2, 0, 5));

        Assert.Equal(Blocks(method, 6, 2, 5), blocks[0]);
        Assert.Empty(blocks[1]);
        Assert.Equal(2, blocks.Count);
    }

    [Fact]
    public void RejectsMissingBlocks() => Assert.Throws<ArgumentNullException>("blocks", () => _finder.Find([], null!));

    // A filter (2..8) of several blocks, its handler at 9, and a catch with none.
    private static ManagedMethodBody Branching() => Body(
        [I(0, CilOperation.LoadNull), I(1, CilOperation.Throw),
         I(2, CilOperation.Pop), Constant(3), I(4, CilOperation.BranchIfTrue, 6),
         I(5, CilOperation.Nop), I(6, CilOperation.Nop), Constant(7), I(8, CilOperation.EndFilter),
         I(9, CilOperation.Pop), I(10, CilOperation.Leave, 13), I(11, CilOperation.Pop), I(12, CilOperation.Leave, 13),
         I(13, CilOperation.Return)],
        [Filter(0, 2, 2, 9, 2), Catch(0, 2, 11, 2)]);
}
