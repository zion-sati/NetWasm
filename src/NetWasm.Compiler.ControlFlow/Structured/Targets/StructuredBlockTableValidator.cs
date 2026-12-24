// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured.Targets;

internal sealed class StructuredBlockTableValidator : IStructuredBlockTableValidator
{
    public void Validate(StructuredMethod method)
    {
        method.RequireBlock(method.EntryBlock);
        foreach (var (key, block) in method.Blocks)
        {
            if (key != block.Id) throw new InvalidOperationException("A structured block key does not match its identity.");
            ValidateExit(block.Exit, method);
        }
    }

    private static void ValidateExit(StructuredBlockExit exit, StructuredMethod method)
    {
        switch (exit)
        {
            case StructuredFallthroughExit { Target: { } target }:
                method.RequireBlock(target);
                break;
            case StructuredBranchExit branch:
                method.RequireBlock(branch.Target);
                break;
            case StructuredConditionalExit conditional:
                method.RequireBlock(conditional.WhenTaken);
                method.RequireBlock(conditional.WhenNotTaken);
                break;
            case StructuredLeaveExit leave:
                method.RequireBlock(leave.Target);
                break;
            case StructuredTerminalExit terminal when terminal.Instruction.Operation is not (
                    CilOperation.Return or CilOperation.Throw or CilOperation.Rethrow or
                    CilOperation.EndFinally or CilOperation.EndFilter):
                throw new InvalidOperationException("A structured terminal exit contains a non-terminal operation.");
        }
    }
}
