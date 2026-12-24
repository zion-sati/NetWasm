// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredContractFixtures;
using New = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class StructuredSourceInstructionMatcherTests
{
    [Fact]
    public void ConstructorRejectsAMissingFinder() =>
        Assert.Throws<ArgumentNullException>(() => new New.StructuredSourceInstructionMatcher(null!));

    [Fact]
    public void AnInstructionThatIsTheSourceOneAtItsOffsetMatches()
    {
        var instruction = I(4, CilOperation.Return);
        var index = Index(instruction);
        var finder = new FakeFinder(instruction);

        new New.StructuredSourceInstructionMatcher(finder).Match(instruction, index);

        Assert.Equal([(4, index)], finder.Asked);
    }

    // Equal instructions are the same instruction: a copy matches.
    [Fact]
    public void AnEqualInstructionMatches()
    {
        var index = Index(I(4, CilOperation.Return));

        new New.StructuredSourceInstructionMatcher(new FakeFinder(I(4, CilOperation.Return))).Match(I(4, CilOperation.Return), index);
    }

    [Fact]
    public void ADifferentInstructionAtTheOffsetIsRejected()
    {
        var index = Index(I(4, CilOperation.Return));
        var matcher = new New.StructuredSourceInstructionMatcher(new FakeFinder(I(4, CilOperation.Nop)));

        var failure = Assert.Throws<InvalidOperationException>(() => matcher.Match(I(4, CilOperation.Return), index));

        Assert.Equal("A structured block instruction does not match its source instruction.", failure.Message);
    }

    [Fact]
    public void AnInstructionTheStreamLacksFailsInTheFinder()
    {
        var matcher = new New.StructuredSourceInstructionMatcher(new New.StructuredSourceInstructionFinder());

        var failure = Assert.Throws<InvalidOperationException>(() =>
            matcher.Match(I(9, CilOperation.Return), Index(I(4, CilOperation.Return))));

        Assert.Equal("A structured instruction is absent from the source instruction stream.", failure.Message);
    }

    private sealed class FakeFinder(CilInstruction found) : New.IStructuredSourceInstructionFinder
    {
        public List<(int Offset, New.StructuredSourceIndex Index)> Asked { get; } = [];

        public CilInstruction Find(int offset, New.StructuredSourceIndex index)
        {
            Asked.Add((offset, index));
            return found;
        }
    }
}
