// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredBranchTargetMatcher : IStructuredBranchTargetMatcher
{
    public void Match(CilInstruction instruction, StructuredBlockId target, StructuredMethod method)
    {
        if (instruction.Operand is not CilOperand.BranchTarget sourceTarget ||
            !method.Blocks.TryGetValue(target, out var targetBlock) ||
            sourceTarget.Offset != targetBlock.StartOffset)
        {
            throw new InvalidOperationException(
                "A structured branch does not match its resolved target.");
        }
    }
}
