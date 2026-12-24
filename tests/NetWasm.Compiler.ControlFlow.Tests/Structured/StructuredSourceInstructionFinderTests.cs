// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredContractFixtures;
using New = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class StructuredSourceInstructionFinderTests
{
    private readonly New.StructuredSourceInstructionFinder _finder = new();

    [Fact]
    public void FindsTheSourceInstructionAtAnOffset()
    {
        var second = I(5, CilOperation.Return);
        var index = Index(I(0, CilOperation.Nop), second);

        Assert.Same(second, _finder.Find(5, index));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    [InlineData(9)]
    public void AnOffsetNoInstructionStartsAtIsRejected(int offset)
    {
        var index = Index(I(0, CilOperation.Nop), I(5, CilOperation.Return));

        var failure = Assert.Throws<InvalidOperationException>(() => _finder.Find(offset, index));

        Assert.Equal("A structured instruction is absent from the source instruction stream.", failure.Message);
    }
}
