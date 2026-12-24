// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class FreshArrayAccessChecker : IFreshArrayAccessChecker
{
    public bool IsInBounds(CilInstruction instruction, List<FreshArrayFact> slots)
    {
        var operands = instruction.Operation switch
        {
            CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or
                CilOperation.LoadArrayElementAddress => 2,
            CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference => 3,
            _ => 0,
        };
        return operands != 0 &&
            slots[^operands] is { Length: { } length } &&
            slots[^(operands - 1)] is { Constant: { } index } &&
            index >= 0 && index < length;
    }
}
