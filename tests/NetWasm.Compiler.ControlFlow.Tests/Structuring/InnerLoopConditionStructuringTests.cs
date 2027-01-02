// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

public sealed class InnerLoopConditionStructuringTests
{
    // Two nested loops over iterators inlined into one method: the outer loop's body has a try, then tests the outer
    // iterator's state and looks for its next match in an inner loop, whose condition is the only test that leaves
    // the outer loop past its body. That condition belongs to the inner loop. Structurize checks that every block
    // still reaches the blocks it does in the graph.
    [Fact]
    public void AnOuterLoopLeftThroughAnInnerLoopsConditionKeepsTheInnerBackEdge()
    {
        var il = new Il();
        void If(CilOperation operation, string target)
        {
            il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
            il.Emit(operation, target);
        }

        il.Label("outer");
        il.Emit(CilOperation.Nop);
        il.Label("innerTry");
        il.Emit(CilOperation.Branch, "work");
        il.Label("throw");
        il.Emit(CilOperation.LoadNull);
        il.Emit(CilOperation.Throw);
        il.Label("work");
        If(CilOperation.BranchIfTrue, "check");
        il.Emit(CilOperation.Branch, "leaveInner");
        il.Label("check");
        If(CilOperation.BranchIfFalse, "leaveInner");
        il.Emit(CilOperation.Branch, "throw");
        il.Label("leaveInner");
        il.Emit(CilOperation.Leave, "state");
        il.Label("innerFault");
        il.Emit(CilOperation.EndFinally);
        il.Label("state");
        If(CilOperation.BranchIfTrue, "first");
        If(CilOperation.BranchIfTrue, "next");
        il.Emit(CilOperation.Branch, "end");
        il.Label("first");
        il.Emit(CilOperation.Branch, "next");
        il.Label("match");
        If(CilOperation.BranchIfFalse, "next");
        il.Emit(CilOperation.Branch, "outer");
        il.Label("next");
        If(CilOperation.BranchIfTrue, "match");
        il.Emit(CilOperation.Nop);
        il.Label("end");
        il.Emit(CilOperation.Leave, "return");
        il.Label("outerFault");
        il.Emit(CilOperation.EndFinally);
        il.Label("return");
        il.Emit(CilOperation.LoadInt32, 0);
        il.Emit(CilOperation.Return);

        Assert.NotNull(Structurize(il.Body(
            Fault("innerTry", "innerFault", "state"),
            Fault("outer", "outerFault", "return"))));

        CilExceptionRegion Fault(string start, string handler, string end) => new(CilExceptionRegionKind.Fault,
            il.Offset(start), il.Offset(handler) - il.Offset(start), il.Offset(handler),
            il.Offset(end) - il.Offset(handler), null, null);
    }
}
