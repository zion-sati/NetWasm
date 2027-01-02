// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Slot = (bool Argument, int Index);

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal static class VariableAddress
{
    // The local or argument whose address the instruction loads.
    public static Slot? Of(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var index } }
            ? (instruction.Operation == CilOperation.LoadArgumentAddress, index)
            : null;
}
