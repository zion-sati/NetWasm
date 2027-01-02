// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// Whether a dispatcher for the code after a protected block can end before the block where that code meets.
public sealed class ContinuationJoinVerifierTests
{
    private readonly ContinuationJoinVerifier _verifier = new();

    [Fact]
    public void AGraphAndADispatcherAreNeeded()
    {
        Assert.Throws<ArgumentNullException>("graph", () => { _verifier.Verify(null!, new([0], 0, 8), 0); });
        Assert.Throws<ArgumentNullException>("pending", () => { _verifier.Verify(Passing(CilOperation.Return), null!, 0); });
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void OnlyABlockAfterTheGroupIsItsJoin(int extent, bool isLeftOut) =>
        Assert.Equal(isLeftOut, Verify(Passing(CilOperation.Branch), [0], 7, extent));

    // One way from 0 comes to 3, the other passes it by for 5, which goes on as 3 does.
    [Theory]
    [InlineData(3, false)]
    [InlineData(7, true)]
    public void NoCodeAfterTheJoinIsInTheDispatcher(int join, bool isLeftOut) =>
        Assert.Equal(isLeftOut, Verify(Passing(CilOperation.Branch), [0], join));

    // A block that ends the method is laid out where it is reached.
    [Fact]
    public void ABlockAfterTheJoinMayEndTheMethod() => Assert.True(Verify(Passing(CilOperation.Return), [0], 3));

    // The second protected block, 6 to 7, or its handler leaves for 10. Only a dispatcher that holds them leaves through
    // it: one for 9 alone doesn't.
    [Theory]
    [InlineData(10, 9, 5, 10, false)]
    [InlineData(9, 10, 5, 10, false)]
    [InlineData(10, 9, 5, 11, true)]
    [InlineData(9, 10, 5, 11, true)]
    [InlineData(10, 10, 9, 10, true)]
    public void NoProtectedBlockInTheDispatcherLeavesForTheJoin(int bodyLeave, int handlerLeave, int target, int join, bool isLeftOut) =>
        Assert.Equal(isLeftOut, Verify(TwoProtectedBlocks(bodyLeave, handlerLeave), [9, target], join));

    // The second protected block leaves for 8, as a leave can't target 9, where the third one starts. The arms of the if in it
    // meet at 13, which could be the join as far as the code after it goes, but 9 can too, and is nearer.
    [Theory]
    [InlineData(8, false)]
    [InlineData(9, true)]
    [InlineData(13, true)]
    public void WhereABlockInAProtectedBlockCouldBeTheJoinItsStartCouldToo(int join, bool isLeftOut) =>
        Assert.Equal(isLeftOut, Verify(AnIfInAProtectedBlock(), [3, 8], join, 3));

    // The target is a loop's condition, and the body before it goes to 7, past the join: from the group's end on, the body is
    // the dispatcher's.
    [Theory]
    [InlineData(2, false)]
    [InlineData(4, true)]
    public void ABodyBeforeTheTargetIsInTheDispatcher(int extent, bool isLeftOut)
    {
        var graph = ExceptionGroups.ExceptionGroupFixtures.State([(4, 3), (3, 4), (4, 5), (3, 7), (7, 8)]).Graph;
        Assert.Equal(isLeftOut, _verifier.Verify(graph, new([4], extent, 10), 5));
    }

    private bool Verify(ControlFlowGraph graph, ImmutableArray<int> targets, int join, int extent = 0) =>
        _verifier.Verify(graph, new(targets, extent, graph.MethodBody.Instructions[^1].NextOffset), graph.GetBlockAtOffset(join).Index);

    // 0: ldarg; brfalse 5, or on to 2: br 3. 3: nop; br 7. 5: nop; then br 7 or the end of the method. 7: return.
    private static ControlFlowGraph Passing(CilOperation end) =>
        ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            I(2, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(3, CilOperation.Nop),
            I(4, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            I(5, CilOperation.Nop),
            end == CilOperation.Return ? I(6, end) : I(6, end, new CilOperand.BranchTarget(7)),
            I(7, CilOperation.Return)));

    // try { leave 3 } catch { leave 8 }  3: nop  try { leave 8 } catch { leave 8 }  8: nop
    // try { if (argument) goto 13; 12: nop  13: nop; leave 16 } finally { }  16: return
    internal static ControlFlowGraph AnIfInAProtectedBlock() =>
        ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.LoadArrayLength),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(3, CilOperation.Nop),
            I(4, CilOperation.Nop),
            I(5, CilOperation.LoadArrayLength),
            I(6, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(8, CilOperation.Nop),
            I(9, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(10, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(12)),
            I(11, CilOperation.Branch, new CilOperand.BranchTarget(13)),
            I(12, CilOperation.Nop),
            I(13, CilOperation.Nop),
            I(14, CilOperation.Leave, new CilOperand.BranchTarget(16)),
            I(15, CilOperation.EndFinally),
            I(16, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 2, 2, 1, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 5, 2, 7, 1, Key(0x02000002), null),
                new CilExceptionRegion(CilExceptionRegionKind.Finally, 9, 6, 15, 1, null, null),
            ],
        });

    // try { leave 5 or 9 } finally { }  5: nop  try { a throwing instruction; leave } catch { leave }  9: nop  10: nop  11: return
    private static ControlFlowGraph TwoProtectedBlocks(int bodyLeave, int handlerLeave) =>
        ControlFlowGraphBuilder.Build(ControlFlowTestSupport.Body(
            CliValueKind.Void,
            1,
            [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(5)),
            I(3, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            I(4, CilOperation.EndFinally),
            I(5, CilOperation.Nop),
            I(6, CilOperation.LoadArrayLength),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(bodyLeave)),
            I(8, CilOperation.Leave, new CilOperand.BranchTarget(handlerLeave)),
            I(9, CilOperation.Branch, new CilOperand.BranchTarget(10)),
            I(10, CilOperation.Branch, new CilOperand.BranchTarget(11)),
            I(11, CilOperation.Return)) with
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 4, 4, 1, null, null),
                new CilExceptionRegion(CilExceptionRegionKind.Catch, 6, 2, 8, 1, Key(0x02000002), null),
            ],
        });
}
