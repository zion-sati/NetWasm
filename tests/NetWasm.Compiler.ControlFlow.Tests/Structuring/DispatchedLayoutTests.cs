// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// Protected blocks the layout in place has no form for. The edge validator, which every layout passes before it is
// returned, compares each branch and leave with the method's graph, so a method that is laid out at all runs as written.
public sealed class DispatchedLayoutTests
{
    // while (more) { try { if (a) goto Second; } catch { } First: first; Second: try { } catch { } if (b) goto First; }
    // The two ways out of the first try enter the cycle after it at different blocks, so they meet nowhere in the loop.
    [Fact]
    public void TwoLeavesIntoACycleInALoop()
    {
        var method = Structurize(Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(15)),
            I(1, CilOperation.Nop),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            I(4, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(5, CilOperation.Leave, new CilOperand.BranchTarget(9)),
            I(6, CilOperation.Pop),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(8, CilOperation.Nop),
            I(9, CilOperation.Nop),
            I(10, CilOperation.Leave, new CilOperand.BranchTarget(13)),
            I(11, CilOperation.Pop),
            I(12, CilOperation.Leave, new CilOperand.BranchTarget(13)),
            I(13, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(14, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(8)),
            I(15, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(16, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(1)),
            I(17, CilOperation.Return)) with
        {
            ExceptionRegions = [Catch(2, 6, 8), Catch(10, 11, 13)],
        });

        Assert.NotNull(method.RejectedLayout);
        Assert.IsType<StructuredDispatcher>(Assert.Single(method.Body.Regions));
    }

    // try { } catch { } and then the loop above: the method starts with a protected block, which is no block of the
    // dispatcher's, so the dispatcher starts at the exit that holds it.
    [Fact]
    public void AMethodThatStartsWithAProtectedBlockEntersItsDispatcherThere()
    {
        var method = Structurize(Body(CliValueKind.Void, 1, [],
            I(0, CilOperation.Leave, new CilOperand.BranchTarget(3)),
            I(1, CilOperation.Pop),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(3)),
            I(3, CilOperation.Branch, new CilOperand.BranchTarget(18)),
            I(4, CilOperation.Nop),
            I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(6, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
            I(7, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(8, CilOperation.Leave, new CilOperand.BranchTarget(12)),
            I(9, CilOperation.Pop),
            I(10, CilOperation.Leave, new CilOperand.BranchTarget(11)),
            I(11, CilOperation.Nop),
            I(12, CilOperation.Nop),
            I(13, CilOperation.Leave, new CilOperand.BranchTarget(16)),
            I(14, CilOperation.Pop),
            I(15, CilOperation.Leave, new CilOperand.BranchTarget(16)),
            I(16, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(17, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(11)),
            I(18, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(19, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            I(20, CilOperation.Return)) with
        {
            ExceptionRegions = [Catch(0, 1, 3), Catch(5, 9, 11), Catch(13, 14, 16)],
        });

        Assert.NotNull(method.RejectedLayout);
        var dispatcher = Assert.IsType<StructuredDispatcher>(Assert.Single(method.Body.Regions));
        Assert.Equal(method.EntryBlock, dispatcher.EntryBlock);
        Assert.DoesNotContain(dispatcher.Blocks, block => block.Occurrence.Block == method.EntryBlock);
        var entered = Assert.Single(dispatcher.Exits, exit => exit.Target == method.EntryBlock);
        Assert.IsType<StructuredExceptionRegion>(Assert.Single(entered.Body.Regions));
    }

    private static CilExceptionRegion Catch(int start, int handler, int end) =>
        new(CilExceptionRegionKind.Catch, start, handler - start, handler, end - handler, TypeKey, null);
}
