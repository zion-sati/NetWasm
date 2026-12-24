// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

// What the by-reference loop versioner's parts read of instructions, and the instructions they make.
internal static class ByRefInstructions
{
    internal static (bool Argument, int Index)? Key(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => (false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => (true, argument),
        _ => null,
    };

    internal static MethodInstanceModel Method(CilInstruction call) => ((CilOperand.MethodInstance)call.Operand).Value;

    internal static CilInstruction Copy(CilInstruction instruction) => Instruction(instruction.Operation, instruction.Operand);

    internal static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    // The intrinsic a call invokes; null for anything else.
    internal static RuntimeIntrinsic? Intrinsic(IRuntimeIntrinsicRegistry intrinsics, CilInstruction instruction) =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance } &&
        intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic)
            ? intrinsic
            : null;
}
