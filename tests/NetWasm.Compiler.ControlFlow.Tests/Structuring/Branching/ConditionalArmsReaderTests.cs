// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// Which arm a conditional branch takes when its condition holds.
public sealed class ConditionalArmsReaderTests
{
    [Theory]
    [InlineData(CilOperation.BranchIfTrue, true)]
    [InlineData(CilOperation.BranchIfFalse, false)]
    public void OnlyBrfalseJumpsWhenItsConditionDoesNotHold(CilOperation operation, bool jumpsWhenTrue)
    {
        var graph = Validate(Body(CliValueKind.Void, 1, [], I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(1, operation, new CilOperand.BranchTarget(3)), I(2, CilOperation.Return), I(3, CilOperation.Return))).Graph;
        var (next, target) = (graph.GetBlockAtOffset(2).Index, graph.GetBlockAtOffset(3).Index);

        var arms = new ConditionalArmsReader(new Classifier(operation)).Read(graph, graph.Entry);

        Assert.Equal(jumpsWhenTrue ? new(target, next) : new ConditionalArms(next, target), arms);
    }

    [Fact]
    public void ABlockThatDoesNotEndInAConditionalBranchHasNone()
    {
        var graph = Validate(Body(CliValueKind.Void, 0, [], I(0, CilOperation.Return))).Graph;

        Assert.Null(new ConditionalArmsReader(new Classifier(CilOperation.BranchIfTrue)).Read(graph, graph.Entry));
    }

    // One operation is a conditional branch.
    private sealed class Classifier(CilOperation conditional) : ICilConditionalBranchClassifier
    {
        public bool Classify(CilOperation operation) => operation == conditional;
    }
}
