// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// The type an instruction names.
internal static class TypeOperands
{
    internal static CliTypeIdentity Type(CilInstruction instruction) => instruction.Operand is CilOperand.TypeIdentity type
        ? type.Value
        : throw new InvalidOperationException("instruction has no signature type operand");

    internal static CliTypeIdentity RectangularArray(CilInstruction instruction)
    {
        var type = Type(instruction);
        return type.Shape == CliTypeShape.Array
            ? type
            : throw new InvalidOperationException("rectangular-array instruction has no array type operand");
    }
}
