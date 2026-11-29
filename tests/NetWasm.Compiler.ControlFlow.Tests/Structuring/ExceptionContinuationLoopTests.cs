// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ExceptionContinuationLoopTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CatchOnlyBackedgeProducesOneLoopAroundTheProtectedRegion(bool filter)
    {
        var method = Structurize(filter ? FilterOnlyLoop() : CatchOnlyLoop());

        var loop = Assert.Single(method.Body.Regions.OfType<StructuredLoop>());
        var region = Assert.Single(loop.Body.Regions.OfType<StructuredExceptionRegion>());
        var group = method.ExceptionGroups[region.Group];
        Assert.Single(method.ExceptionGroups);
        Assert.Equal(0, region.FallthroughContinuation!.Value.Value);
        Assert.Empty(group.NormalContinuations[0].Body.Regions);
        Assert.Single(group.NormalContinuations[1].Body.Regions);
    }

    [Fact]
    public void CatchOnlyBackedgeRunsNestedFinallyBeforeContinuingTheLoop()
    {
        var body = Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(14)),
            I(1, CilOperation.Nop),
            I(2, CilOperation.Call, new CilOperand.Entity(NoArgumentStaticCallKey)),
            I(3, CilOperation.Pop),
            I(4, CilOperation.Leave, new CilOperand.BranchTarget(17)),
            I(5, CilOperation.Pop),
            I(6, CilOperation.Nop),
            I(7, CilOperation.Call, new CilOperand.Entity(NoArgumentStaticCallKey)),
            I(8, CilOperation.Pop),
            I(9, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(10, CilOperation.EndFinally),
            I(11, CilOperation.Leave, new CilOperand.BranchTarget(12)),
            I(12, CilOperation.Nop),
            I(13, CilOperation.Branch, new CilOperand.BranchTarget(14)),
            I(14, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(15, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            I(16, CilOperation.Return),
            I(17, CilOperation.Return)) with
        {
            ExceptionRegions =
            [new(CilExceptionRegionKind.Finally, 7, 3, 10, 1, null, null),
             new(CilExceptionRegionKind.Catch, 2, 3, 5, 7, TypeKey, null)],
        };

        var method = Structurize(body);

        var loop = Assert.Single(method.Body.Regions.OfType<StructuredLoop>());
        var region = Assert.Single(loop.Body.Regions.OfType<StructuredExceptionRegion>());
        var group = method.ExceptionGroups[region.Group];
        var handler = Assert.Single(group.Clauses);
        var cleanup = Assert.Single(handler.HandlerBody.Regions.OfType<StructuredExceptionRegion>());
        Assert.Equal(CilExceptionRegionKind.Finally,
            Assert.Single(method.ExceptionGroups[cleanup.Group].Clauses).Kind);
        Assert.Equal(2, method.ExceptionGroups.Count);
        Assert.Empty(group.NormalContinuations[0].Body.Regions);
    }

    // A loop inside a protected region whose finally stays, holding a try: the region's protected code is one range, so
    // the sequence reaches the nested try as it reaches one that is no part of another, and falls out of it into the
    // code after it. Its first continuation is left empty, as the sequence runs that code; built as a continuation it
    // would claim the loop's blocks there, and a loop in that code that leaves the region would be clipped out of the
    // enclosing loop's body (#275).
    [Fact]
    public void ANestedTryTheSequenceReachesFallsThroughToTheCodeAfterIt()
    {
        var body = Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Branch, new CilOperand.BranchTarget(10)),
            I(2, CilOperation.Nop),
            I(3, CilOperation.Call, new CilOperand.Entity(NoArgumentStaticCallKey)),
            I(4, CilOperation.Pop),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(6, CilOperation.Pop),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(15)),
            I(8, CilOperation.Call, new CilOperand.Entity(NoArgumentStaticCallKey)),
            I(9, CilOperation.Pop),
            I(10, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(11, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(2)),
            I(12, CilOperation.Leave, new CilOperand.BranchTarget(15)),
            I(13, CilOperation.Nop),
            I(14, CilOperation.EndFinally),
            I(15, CilOperation.Return)) with
        {
            ExceptionRegions =
            [new(CilExceptionRegionKind.Catch, 3, 3, 6, 2, TypeKey, null),
             new(CilExceptionRegionKind.Finally, 0, 13, 13, 2, null, null)],
        };

        var method = Structurize(body);

        var outer = method.ExceptionGroups[Assert.Single(method.Body.Regions.OfType<StructuredExceptionRegion>()).Group];
        var code = Assert.IsType<StructuredExceptionCode>(Assert.Single(outer.ProtectedParts));
        var loop = Assert.Single(code.Body.Regions.OfType<StructuredLoop>());
        var region = Assert.Single(loop.Body.Regions.OfType<StructuredExceptionRegion>());
        Assert.Equal(0, region.FallthroughContinuation!.Value.Value);
        Assert.Empty(method.ExceptionGroups[region.Group].NormalContinuations[0].Body.Regions);
        Assert.Contains(loop.Body.Regions, part => part is StructuredCode { Occurrence.Role: StructuredBlockRole.Owner } owned &&
            method.Blocks[owned.Occurrence.Block].StartOffset == 8);
    }

    private static CilMethodBody FilterOnlyLoop() => Body(
        CliValueKind.Void, 1, [],
        I(0, CilOperation.Branch, new CilOperand.BranchTarget(12)),
        I(1, CilOperation.Nop),
        I(2, CilOperation.Call, new CilOperand.Entity(NoArgumentStaticCallKey)),
        I(3, CilOperation.Pop),
        I(4, CilOperation.Leave, new CilOperand.BranchTarget(15)),
        I(5, CilOperation.Pop),
        I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        I(7, CilOperation.EndFilter),
        I(8, CilOperation.Pop),
        I(9, CilOperation.Leave, new CilOperand.BranchTarget(10)),
        I(10, CilOperation.Nop),
        I(11, CilOperation.Branch, new CilOperand.BranchTarget(12)),
        I(12, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(13, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
        I(14, CilOperation.Return),
        I(15, CilOperation.Return)) with
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Filter, 2, 3, 8, 2, null, 5)],
    };

    internal static CilMethodBody CatchOnlyLoop() => Body(
        CliValueKind.Void,
        1,
        [],
        I(0, CilOperation.Branch, new CilOperand.BranchTarget(9)),
        I(1, CilOperation.Nop),
        I(2, CilOperation.Call, new CilOperand.Entity(NoArgumentStaticCallKey)),
        I(3, CilOperation.Pop),
        I(4, CilOperation.Leave, new CilOperand.BranchTarget(12)),
        I(5, CilOperation.Pop),
        I(6, CilOperation.Leave, new CilOperand.BranchTarget(7)),
        I(7, CilOperation.Nop),
        I(8, CilOperation.Branch, new CilOperand.BranchTarget(9)),
        I(9, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(10, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
        I(11, CilOperation.Return),
        I(12, CilOperation.Return)) with
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Catch, 2, 3, 5, 2, TypeKey, null)],
    };
}
