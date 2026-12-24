// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

public sealed class StructuredBlockExitTests
{
    [Fact]
    public void AFallthroughContinuesToItsTargetAndIsNoInstruction()
    {
        var exit = new StructuredFallthroughExit(new(1));

        Assert.Equal([new(1)], exit.GetSuccessors());
        Assert.Null(exit.GetOffset());
        Assert.Empty(new StructuredFallthroughExit(null).GetSuccessors());
    }

    [Fact]
    public void ABranchContinuesToItsTargetFromItsInstruction()
    {
        var exit = new StructuredBranchExit(2, new(3));

        Assert.Equal([new(3)], exit.GetSuccessors());
        Assert.Equal(2, exit.GetOffset());
    }

    [Fact]
    public void AConditionContinuesToTheTakenBlockThenTheOther()
    {
        var exit = new StructuredConditionalExit(
            new(6, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(7), new(8));

        Assert.Equal([new(7), new(8)], exit.GetSuccessors());
        Assert.Equal(6, exit.GetOffset());
    }

    [Fact]
    public void ALeaveContinuesToItsTargetFromItsInstruction()
    {
        var exit = new StructuredLeaveExit(4, new(5));

        Assert.Equal([new(5)], exit.GetSuccessors());
        Assert.Equal(4, exit.GetOffset());
    }

    [Fact]
    public void ATerminalContinuesNowhereFromItsInstruction()
    {
        var exit = new StructuredTerminalExit(I(9, CilOperation.Return));

        Assert.Empty(exit.GetSuccessors());
        Assert.Equal(9, exit.GetOffset());
    }
}
