// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IDirectCallReader
{
    // The method the instruction calls directly and without suspending, or null when it is no such call.
    MethodInstanceModel? Read(CilInstruction instruction);
}

// A call instruction naming its method, which does not suspend the caller: the call that runs that method's body and
// nothing else. A callvirt is not one, even to a sealed method: it checks its receiver for null first.
internal sealed class DirectCallReader : IDirectCallReader
{
    public MethodInstanceModel? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var callee }, Suspends: false }
            ? callee
            : null;
    }
}
