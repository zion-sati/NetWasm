// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A local by its number, or an argument by the complement of its.
internal readonly record struct TrackedVariable(int Number)
{
    public static TrackedVariable Local(int local) => new(local);

    public static TrackedVariable Argument(int argument) => new(~argument);

    // The one an instruction loads, stores or takes the address of.
    public static TrackedVariable Of(CilInstruction instruction)
    {
        var number = ((CilOperand.Index)instruction.Operand).Value;
        return instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress
            ? Local(number)
            : Argument(number);
    }
}
