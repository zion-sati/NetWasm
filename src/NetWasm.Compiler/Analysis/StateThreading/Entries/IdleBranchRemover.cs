// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// A test whose both ways lead to the same instruction only takes its value off the stack.
internal sealed class IdleBranchRemover : IMethodRewriteRule
{
    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        ImmutableArray<CilInstruction>.Builder? result = null;
        // Where code goes on from after each instruction, past those that do nothing: from the end back.
        var onward = body.Instructions[^1].NextOffset;
        for (var index = body.Instructions.Length - 1; index >= 0; index--)
        {
            var instruction = body.Instructions[index];
            if (instruction is { Operation: CilOperation.BranchIfTrue or CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var target } } &&
                target > instruction.Offset && target <= onward)
            {
                (result ??= body.Instructions.ToBuilder())[index] = instruction with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
            }
            if (instruction.Operation != CilOperation.Nop) onward = instruction.Offset;
        }
        return result is null ? body : body with { Instructions = result.MoveToImmutable() };
    }
}
