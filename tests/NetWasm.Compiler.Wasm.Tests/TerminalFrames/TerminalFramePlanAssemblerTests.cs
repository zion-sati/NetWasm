// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.TerminalFrames;

public sealed class TerminalFramePlanAssemblerTests
{
    private static readonly StructuredIf Branch = If(2, Sequence(Code(3)), Sequence(Code(4)));

    private static TerminalBranchValueFramePlan Assemble(FramedSide side, bool firstLeaves = false, bool secondLeaves = false,
        bool leavesBeforeTail = false, bool prefix = true) => new TerminalFramePlanAssembler().Assemble(Branch,
            new(Set(3), Set(4), Set(2), prefix ? [Code(1)] : [], [Code(5)], firstLeaves, secondLeaves, leavesBeforeTail), side, [7]);

    [Fact]
    public void TheFramedArmLeavesBeforeTheUnframedTail()
    {
        var plan = Assemble(new(false, true), leavesBeforeTail: true);

        Assert.Equal(Branch.Condition, plan.Condition);
        Assert.Same(Branch.WhenTrue, plan.WhenTrue);
        Assert.Same(Branch.WhenFalse, plan.WhenFalse);
        Assert.False(plan.FramedWhenTrue);
        Assert.True(plan.DefersRootFrame);
        Assert.Equal("1", Show(plan.UnframedPrefix!));
        Assert.Equal("5", Show(plan.UnframedTail!));
        Assert.Equal([7], plan.IncomingScalarLocals);
    }

    [Theory]
    [InlineData(true, false, "3", "4,5")]
    [InlineData(false, true, "3,5", "4")]
    public void TheArmThatStaysCarriesTheTail(bool firstLeaves, bool secondLeaves, string whenTrue, string whenFalse)
    {
        var plan = Assemble(new(true, false), firstLeaves, secondLeaves, prefix: false);

        Assert.Equal((whenTrue, whenFalse), (Show(plan.WhenTrue), Show(plan.WhenFalse)));
        Assert.True(plan.FramedWhenTrue);
        Assert.False(plan.DefersRootFrame);
        Assert.Null(plan.UnframedPrefix);
        Assert.Null(plan.UnframedTail);
        Assert.All(plan.WhenFalse.Regions.Cast<StructuredCode>(),
            code => Assert.Equal(StructuredBlockRole.Owner, code.Occurrence.Role));
    }

    [Fact]
    public void ArmsThatBothFlowOnEachCarryTheTailOneAsAReplica()
    {
        var plan = Assemble(new(true, true));

        Assert.Equal(("3,5", "4,5"), (Show(plan.WhenTrue), Show(plan.WhenFalse)));
        Assert.Equal([StructuredBlockRole.Owner, StructuredBlockRole.Owner],
            plan.WhenTrue.Regions.Cast<StructuredCode>().Select(code => code.Occurrence.Role));
        Assert.Equal([StructuredBlockRole.Owner, StructuredBlockRole.ExecutingReplica],
            plan.WhenFalse.Regions.Cast<StructuredCode>().Select(code => code.Occurrence.Role));
        Assert.True(plan.DefersRootFrame);
        Assert.Equal("1", Show(plan.UnframedPrefix!));
    }
}
