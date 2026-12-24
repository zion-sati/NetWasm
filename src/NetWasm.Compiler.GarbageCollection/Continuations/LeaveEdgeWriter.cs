// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal sealed class LeaveEdgeWriter(ICleanupRouter router) : ILeaveEdgeWriter
{
    private readonly ICleanupRouter _router = router ?? throw new ArgumentNullException(nameof(router));

    public void Write(ExceptionFlow flow, BasicBlock block)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(block);
        var normal = flow.Normal[block.Index];
        normal.Clear();
        var target = ((CilOperand.BranchTarget)block.Terminator.Operand).Offset;
        normal.UnionWith(_router.Route(flow, block.Terminator.Offset, target, exceptionalExit: false));
    }
}
