// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal sealed class CodeLabelResolver : ICodeLabelResolver
{
    public ImmutableArray<CilInstruction> Resolve(LabeledCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return
        [
            .. code.Instructions.Select((placed, offset) => placed.Instruction with
            {
                Offset = offset,
                NextOffset = offset + 1,
                OriginalOffset = placed.Instruction.SourceOffset,
                Operand = placed.Target is { } target ? new CilOperand.BranchTarget(code.Starts[target]) : placed.Instruction.Operand,
            }),
        ];
    }
}
