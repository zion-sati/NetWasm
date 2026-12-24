// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using New = NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class StructuredSourceIndexerTests
{
    private readonly New.StructuredSourceIndexer _indexer = new();

    [Fact]
    public void IndexesTheInstructionsInOrderByOffset()
    {
        CilInstruction[] source = [I(0, CilOperation.Nop), I(3, CilOperation.Nop), I(7, CilOperation.Return)];

        var index = _indexer.Index([.. source]);

        Assert.Equal(source, index.Instructions);
        Assert.Equal([0, 3, 7], index.Offsets);
        Assert.Equal(3, index.ByOffset.Count);
        Assert.All(source, instruction => Assert.Same(instruction, index.ByOffset[instruction.Offset]));
    }

    [Fact]
    public void NoInstructionsIndexToNothing()
    {
        var index = _indexer.Index(ImmutableArray<CilInstruction>.Empty);

        Assert.Empty(index.Instructions);
        Assert.Empty(index.Offsets);
        Assert.Empty(index.ByOffset);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 0)]
    public void OffsetsThatDoNotStrictlyAscendAreRejected(int first, int second)
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            _indexer.Index([I(first, CilOperation.Nop), I(second, CilOperation.Return)]));

        Assert.Equal("Structured source instructions are not strictly ordered and unique.", failure.Message);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(3)]
    public void AnInstructionThatEndsBeforeItStartsOrWhereItStartsIsRejected(int next)
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            _indexer.Index([new CilInstruction(4, next, CilOperation.Nop, new CilOperand.None())]));

        Assert.Equal("Structured source instructions are not strictly ordered and unique.", failure.Message);
    }
}
