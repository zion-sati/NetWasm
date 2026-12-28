// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal sealed class CalleeAccessRewriter : ICalleeAccessRewriter
{
    public CilInstruction Rewrite(CilInstruction instruction, InlinedCall call, CalleeLocals locals)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(call);
        var rewritten = instruction.Operation switch
        {
            CilOperation.LoadArgument when call.Receiver is { } receiver &&
                instruction.Operand is CilOperand.Index { Value: 0 } => receiver,
            CilOperation.LoadArgument when instruction.Operand is CilOperand.Index argument &&
                call.Forwarded.TryGetValue(argument.Value, out var load) => load,
            CilOperation.LoadArgument => Rewrite(
                instruction,
                CilOperation.LoadLocal,
                locals.ArgumentStart),
            // A forwarded value is read in place: its field reads use the caller slot's address.
            CilOperation.LoadArgumentAddress when instruction.Operand is CilOperand.Index argument &&
                call.Forwarded.TryGetValue(argument.Value, out var source) => source with
                {
                    Operation = source.Operation == CilOperation.LoadArgument
                        ? CilOperation.LoadArgumentAddress
                        : CilOperation.LoadLocalAddress,
                },
            CilOperation.LoadArgumentAddress => Rewrite(
                instruction,
                CilOperation.LoadLocalAddress,
                locals.ArgumentStart),
            CilOperation.StoreArgument => Rewrite(
                instruction,
                CilOperation.StoreLocal,
                locals.ArgumentStart),
            CilOperation.LoadLocal or
            CilOperation.LoadLocalAddress or
            CilOperation.StoreLocal => Rewrite(
                instruction,
                instruction.Operation,
                locals.LocalStart),
            _ => instruction,
        };
        return rewritten with
        {
            Offset = -1,
            NextOffset = -1,
            OriginalOffset = call.Call.SourceOffset,
            SequencePointOffset = call.Call.SequencePointOffset,
        };
    }

    private static CilInstruction Rewrite(
        CilInstruction instruction,
        CilOperation operation,
        int start)
    {
        if (instruction.Operand is not CilOperand.Index index)
        {
            throw new InvalidOperationException(
                "Inline argument and local operations require index operands.");
        }

        return instruction with
        {
            Operation = operation,
            Operand = new CilOperand.Index(start + index.Value),
        };
    }
}
