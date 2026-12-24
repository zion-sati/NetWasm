// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredContractFixtures;
using New = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class StructuredBlockRangeMatcherTests
{
    private static readonly CilInstruction First = I(0, CilOperation.Nop);
    private static readonly CilInstruction Second = I(2, CilOperation.Nop);
    private static readonly CilInstruction Third = I(4, CilOperation.Return);

    private readonly New.StructuredBlockRangeMatcher _matcher = new();
    private readonly New.StructuredSourceIndex _index = Index(First, Second, Third);

    [Fact]
    public void ABlockOfTheInstructionsOfItsRangeMatches() =>
        _matcher.Match(Block(0, 4, First, Second), null, _index);

    // The exit's instruction is the range's last one.
    [Fact]
    public void ABlockOfTheInstructionsOfItsRangeThenItsExitMatches() =>
        _matcher.Match(Block(2, 6, Second), Third, _index);

    [Fact]
    public void ABlockOfOnlyItsExitMatches() =>
        _matcher.Match(Block(4, 5), Third, _index);

    // A range that starts or ends between instructions holds the instructions that start inside it.
    [Fact]
    public void ARangeBetweenOffsetsHoldsTheInstructionsThatStartInsideIt() =>
        _matcher.Match(Block(1, 3, Second), null, _index);

    [Fact]
    public void ARangePastTheEndOfTheStreamEndsWithTheLastInstruction() =>
        _matcher.Match(Block(0, 99, First, Second, Third), null, _index);

    // Past the end of the stream there is nothing to represent: a block with nothing there is the range's, and a block
    // with an instruction is not.
    [Fact]
    public void ARangeStartingPastTheEndOfTheStreamHoldsNothing()
    {
        _matcher.Match(Block(50, 99), null, _index);

        Assert.Throws<InvalidOperationException>(() => _matcher.Match(Block(50, 99, First), null, _index));
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(4, 0)]
    public void ABlockWhoseRangeIsEmptyOrBackwardsIsRejected(int start, int end) =>
        Assert.Throws<InvalidOperationException>(() => _matcher.Match(Block(start, end), null, _index));

    [Fact]
    public void ABlockThatLeavesOutAnInstructionOfItsRangeIsRejected()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => _matcher.Match(Block(0, 4, First), null, _index));

        Assert.Equal("A structured block does not exactly represent its source instruction range.", failure.Message);
    }

    [Fact]
    public void ABlockThatHoldsAnInstructionOtherThanTheSourceOneIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => _matcher.Match(Block(0, 4, First, I(2, CilOperation.Return)), null, _index));

    [Fact]
    public void ABlockWhoseExitIsNotTheLastInstructionOfItsRangeIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => _matcher.Match(Block(2, 6, Second), Second, _index));

    [Fact]
    public void ABlockWithAnExitForARangeThatHasNoneIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => _matcher.Match(Block(0, 4, First, Second), Third, _index));

    private static New.StructuredBlockDefinition Block(int start, int end, params CilInstruction[] instructions) =>
        new(new New.StructuredBlockId(0), start, [.. instructions], ImmutableArray<CliValueKind>.Empty, new New.StructuredFallthroughExit(null))
        {
            EndOffset = end,
        };
}
