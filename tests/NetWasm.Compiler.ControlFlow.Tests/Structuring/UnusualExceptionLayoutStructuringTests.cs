// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// ECMA-335 places a handler anywhere outside its try, and CoreCLR accepts layouts no C# compiler emits: a nested
// handler before its try, and the enclosing group's own code between a nested try and its handler. A group's code ends
// where its try or its last handler ends, whichever is later, so its parent is the group whose try or handler holds it
// from its try to there. Each method structures, and each group continues where its leaves go. A jump that leaves no
// block is a branch here, as LeaveRewriter makes such a leave before structuring.
public sealed class UnusualExceptionLayoutStructuringTests
{
    // try { goto Entry; Handler: catch { leave Next } Entry: nop; Try: try { leave Next } Next: leave Exit }
    // catch { leave Exit } Exit: return. The branch to the entry point is the one the try reentry lowerer writes.
    [Fact]
    public void AGroupHoldingAHandlerBeforeItsTryStructures()
    {
        var method = Structurize(Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(3, CilOperation.Nop),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.Pop),
            I(6, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(8, CilOperation.Pop),
            I(9, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(10, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 4, 3, 1, 2, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 8, 8, 2, Key(0x02000002), null),
            ],
        });

        var outer = Assert.Single(method.TopLevelExceptionGroups);
        Assert.Equal([10], method.ExceptionGroups[outer].NormalContinuations.Select(continuation => continuation.TargetOffset));
        var inner = Assert.Single(method.ExceptionGroups.Values, group => group.TryOffset == 4);
        Assert.Equal([7], inner.NormalContinuations.Select(continuation => continuation.TargetOffset));
    }

    // The same group one level deeper: the group around it reads its code too, and so does the group around that one.
    [Fact]
    public void AGroupHoldingOneThatHoldsAHandlerBeforeItsTryStructures()
    {
        var method = Structurize(Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(3, CilOperation.Nop),
            I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(5, CilOperation.Pop),
            I(6, CilOperation.Leave, new CilOperand.BranchTarget(7)),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(8, CilOperation.Pop),
            I(9, CilOperation.Leave, new CilOperand.BranchTarget(10)),
            I(10, CilOperation.Leave, new CilOperand.BranchTarget(13)),
            I(11, CilOperation.Pop),
            I(12, CilOperation.Leave, new CilOperand.BranchTarget(13)),
            I(13, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 4, 3, 1, 2, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 8, 8, 2, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 11, 11, 2, Key(0x02000002), null),
            ],
        });

        var outermost = Assert.Single(method.TopLevelExceptionGroups);
        Assert.Equal([13], method.ExceptionGroups[outermost].NormalContinuations.Select(continuation => continuation.TargetOffset));
        Assert.Equal(3, method.ExceptionGroups.Count);
    }

    // A group with its handler first whose try starts where a group inside it starts: the group around it holds it,
    // not the inner group, whose try reaches past where the group's span (from its handler) would end at its handler.
    [Fact]
    public void AHandlerBeforeATryThatStartsWithAnotherTryStructures()
    {
        var method = Structurize(Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            I(3, CilOperation.Nop),
            I(4, CilOperation.Nop),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(6, CilOperation.Pop),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(8, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            I(9, CilOperation.Leave, new CilOperand.BranchTarget(12)),
            I(10, CilOperation.Pop),
            I(11, CilOperation.Leave, new CilOperand.BranchTarget(12)),
            I(12, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 4, 2, 6, 2, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 4, 5, 1, 2, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 10, 10, 2, Key(0x02000002), null),
            ],
        });

        var outer = Assert.Single(method.TopLevelExceptionGroups);
        Assert.Equal([12], method.ExceptionGroups[outer].NormalContinuations.Select(continuation => continuation.TargetOffset));
        Assert.Equal([9], Assert.Single(method.ExceptionGroups.Values, group => group.TryLength == 5)
            .NormalContinuations.Select(continuation => continuation.TargetOffset));
        Assert.Equal([8], Assert.Single(method.ExceptionGroups.Values, group => group.TryLength == 2)
            .NormalContinuations.Select(continuation => continuation.TargetOffset));
    }

    // loop: nop; try { try { leave Gap } Gap: if (!x) leave loop; if (!x) leave Exit; goto After;
    // Handler: catch { leave After } After: leave Exit } catch { leave Exit } Exit: return. The code between the
    // nested try and its handler is the outer group's: its leaves out of the outer try (back to the loop and on to the
    // exit) are the outer group's continuations.
    [Fact]
    public void CodeBetweenANestedTryAndItsHandlerIsTheOuterGroups()
    {
        var method = Structurize(NestedTryGap(CilOperation.Branch));

        var outer = Assert.Single(method.TopLevelExceptionGroups);
        Assert.Equal([0, 15], method.ExceptionGroups[outer].NormalContinuations.Select(continuation => continuation.TargetOffset));
    }

    // try { } catch { try { leave Gap } Gap: if (x) goto Later; leave Exit; Handler: catch { leave Later }
    // Later: leave Exit } Exit: return. The code between the try in the outer handler and its own handler is the outer
    // handler's: its leave out of the outer group continues the outer group.
    [Fact]
    public void CodeBetweenATryInAHandlerAndItsHandlerIsTheOuterGroups()
    {
        var method = Structurize(HandlerTryGap(CilOperation.Branch));

        var outer = Assert.Single(method.TopLevelExceptionGroups);
        Assert.Equal([12], method.ExceptionGroups[outer].NormalContinuations.Select(continuation => continuation.TargetOffset));
    }

    // The same layouts with the jump within the outer group left a leave: structuring takes a leave that exits no block
    // only once LeaveRewriter has made it a branch, and refuses one that stays in its group rather than give the group
    // a continuation inside itself.
    [Fact]
    public void ALeaveThatStaysInItsGroupIsRefused()
    {
        foreach (var body in new[] { NestedTryGap(CilOperation.Leave), HandlerTryGap(CilOperation.Leave) })
        {
            var refused = Assert.Throws<InvalidOperationException>(() => Structurize(body));
            Assert.Contains("stays in its exception group", refused.Message, StringComparison.Ordinal);
        }
    }

    private static CilMethodBody NestedTryGap(CilOperation jump) => Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Nop),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(3)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6)),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(0)),
            I(6, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(7, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9)),
            I(8, CilOperation.Leave, new CilOperand.BranchTarget(15)),
            I(9, jump, new CilOperand.BranchTarget(12)),
            I(10, CilOperation.Pop),
            I(11, CilOperation.Leave, new CilOperand.BranchTarget(12)),
            I(12, CilOperation.Leave, new CilOperand.BranchTarget(15)),
            I(13, CilOperation.Pop),
            I(14, CilOperation.Leave, new CilOperand.BranchTarget(15)),
            I(15, CilOperation.Return)) with
    {
        ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 1, 2, 10, 2, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 1, 12, 13, 2, Key(0x02000002), null),
            ],
    };

    private static CilMethodBody HandlerTryGap(CilOperation jump) => Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(12)),
            I(2, CilOperation.Pop),
            I(3, CilOperation.Nop),
            I(4, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            I(5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(6, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8)),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(12)),
            I(8, jump, new CilOperand.BranchTarget(11)),
            I(9, CilOperation.Pop),
            I(10, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(11, CilOperation.Leave, new CilOperand.BranchTarget(12)),
            I(12, CilOperation.Return)) with
    {
        ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 3, 2, 9, 2, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 2, 2, 10, Key(0x02000002), null),
            ],
    };
}
