// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredContractFixtures;
using New = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class StructuredBranchTargetMatcherTests
{
    private readonly New.StructuredBranchTargetMatcher _matcher = new();

    [Fact]
    public void ABranchToTheStartOfTheTargetBlockMatches()
    {
        var method = Method();
        var start = method.Blocks[method.EntryBlock].StartOffset;

        _matcher.Match(I(3, CilOperation.Branch, new CilOperand.BranchTarget(start)), method.EntryBlock, method);
    }

    [Fact]
    public void AnInstructionWithoutABranchTargetIsRejected()
    {
        var method = Method();

        Assert.Throws<InvalidOperationException>(() =>
            _matcher.Match(I(3, CilOperation.Branch, new CilOperand.ConstantI4(0)), method.EntryBlock, method));
    }

    [Fact]
    public void ATargetBlockTheMethodLacksIsRejected()
    {
        var method = Method();

        var failure = Assert.Throws<InvalidOperationException>(() =>
            _matcher.Match(I(3, CilOperation.Branch, new CilOperand.BranchTarget(0)), new New.StructuredBlockId(99), method));

        Assert.Equal("A structured branch does not match its resolved target.", failure.Message);
    }

    [Fact]
    public void ABranchToAnotherOffsetThanTheBlocksStartIsRejected()
    {
        var method = Method();
        var start = method.Blocks[method.EntryBlock].StartOffset;

        Assert.Throws<InvalidOperationException>(() =>
            _matcher.Match(I(3, CilOperation.Branch, new CilOperand.BranchTarget(start + 1)), method.EntryBlock, method));
    }
}
