// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.Types;

public sealed class StaticFieldAccessClassifier : IStaticFieldAccessClassifier
{
    public bool Classify(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation is CilOperation.LoadStaticField or CilOperation.StoreStaticField or
                CilOperation.LoadStaticFieldAddress &&
            instruction.Operand is CilOperand.FieldInstance or CilOperand.Entity;
    }
}
