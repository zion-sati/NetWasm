// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A statement of a loop body, s = s op e, where op is add, or, xor or and over
// a 32- or 64-bit integer: wrapping integer arithmetic reassociates, so an
// unrolled body's copies may fold into accumulators of their own, which start
// at the operation's identity and join s when the unrolled loop ends.
internal sealed record IntegerFold(int Accumulator, CilOperation Operation, CliValueKind Kind)
{
    // 0, or all ones for and.
    public CilInstruction Identity() => Kind == CliValueKind.I8
        ? new(0, 1, CilOperation.LoadInt64, new CilOperand.ConstantI8(Operation == CilOperation.BitwiseAnd ? -1 : 0))
        : new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(Operation == CilOperation.BitwiseAnd ? -1 : 0));
}
