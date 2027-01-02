// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// `i = start` right ahead of the loop, as a for statement compiles, and `i < end`.
internal sealed class FixedIterationCountReader : IFixedIterationCountReader
{
    public long? Read(ImmutableArray<CilInstruction> instructions, int jump, ElementwiseLoopHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);
        return jump >= 2 &&
            header.End.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray() is [{ Operand: CilOperand.ConstantI4 { Value: var end } }] &&
            instructions[jump - 1] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } && local == header.Counter &&
            instructions[jump - 2] is { Operand: CilOperand.ConstantI4 { Value: var start } }
            ? (long)end - start
            : null;
    }
}
