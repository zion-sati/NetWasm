// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The last instructions of the two operands an instruction consumes, the left one first.
internal readonly record struct OperandPair(int Left, int Right);

internal interface IOperandPairReader
{
    // The two operands that end at instructions[last], when both lie wholly at or after start; null otherwise.
    OperandPair? Read(ImmutableArray<CilInstruction> instructions, int start, int last);
}

// Each operand is an integer constant the constant reader reads (an ldc.i4 and the conversion widening it are one
// operand) or else one instruction; the caller checks what those instructions are. A value that entered a block may
// have come from any of its predecessors, so a caller passes the block's first instruction as start and an ldc.i4 just
// before a conversion that starts the block is no part of its operand.
internal sealed class OperandPairReader(IIntegerConstantReader constants) : IOperandPairReader
{
    private readonly IIntegerConstantReader _constants = constants ?? throw new ArgumentNullException(nameof(constants));

    public OperandPair? Read(ImmutableArray<CilInstruction> instructions, int start, int last)
    {
        if (last <= start) return null;
        var left = First(instructions, last) - 1;
        return left >= start && First(instructions, left) >= start ? new OperandPair(left, last) : null;
    }

    private int First(ImmutableArray<CilInstruction> instructions, int last) => _constants.Read(instructions, last)?.First ?? last;
}
