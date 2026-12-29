// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A local that some block reads before writing it carries its value between blocks, in the state; every other local
// keeps its value only within the block that wrote it, and loses it at the block's end. Both forms of state, an array
// and a trie, read, write and forget the same way.
public sealed class BlockLocalValuesTests
{
    // Block 0 writes local 1 then reads it; block 1 reads local 0 before writing it. Local 2 is not followed.
    private static readonly ImmutableArray<BasicBlock> Blocks =
    [
        new(0, 0, [I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), I(1, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(2, CilOperation.LoadLocal, new CilOperand.Index(1)), I(3, CilOperation.LoadLocal, new CilOperand.Index(9))]),
        new(1, 4, [I(4, CilOperation.LoadLocal, new CilOperand.Index(0)), I(5, CilOperation.LoadLocal, new CilOperand.Index(2)),
            I(6, CilOperation.StoreLocal, new CilOperand.Index(0))]),
    ];

    [Fact]
    public void AnArrayStateHoldsOnlyTheLocalsThatCrossBlocks()
    {
        var values = new BlockLocalValues<int>(Blocks, 3, local => local != 2);
        Assert.Equal(1, values.Crossing);
        var state = new int[values.Crossing];

        values.Write(state, 0, 5);
        values.Write(state, 1, 7);
        Assert.Equal((5, 7), (values.Read(state, 0), values.Read(state, 1)));
        values.Forget(state, 0);
        values.Forget(state, 1);
        Assert.Equal((0, 7), (values.Read(state, 0), values.Read(state, 1)));
        values.EndBlock();
        Assert.Equal(0, values.Read(state, 1));
    }

    [Fact]
    public void ATrieStateHoldsOnlyTheLocalsThatCrossBlocks()
    {
        var values = new BlockLocalValues<int>(Blocks, 3, local => local != 2);
        var empty = LocalValueTrie<int>.Empty(values.Crossing);

        var written = values.Write(values.Write(empty, 0, 5), 1, 7);
        Assert.Equal((5, 7), (values.Read(written, 0), values.Read(written, 1)));
        Assert.Same(written, values.Forget(written, 1));
        Assert.Equal(0, values.Read(values.Forget(written, 0), 0));
        values.EndBlock();
        Assert.Equal(0, values.Read(written, 1));
    }

    // The arguments come after the three locals.
    [Theory]
    [InlineData(CilOperation.StoreLocal, 2, true)]
    [InlineData(CilOperation.LoadLocal, 2, false)]
    [InlineData(CilOperation.StoreArgument, 5, true)]
    [InlineData(CilOperation.LoadArgument, 5, false)]
    public void AVariableIsALocalOrAnArgument(CilOperation operation, int variable, bool stores)
    {
        Assert.Equal((variable, stores), BlockLocalValues<int>.VariableAccess(I(0, operation, new CilOperand.Index(2)), 3));
        Assert.Null(BlockLocalValues<int>.VariableAccess(I(0, CilOperation.LoadLocalAddress, new CilOperand.Index(2)), 3));
    }

    private static CilInstruction I(int offset, CilOperation operation, CilOperand operand) => new(offset, offset + 1, operation, operand);
}
