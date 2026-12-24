// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes;

// The instructions whose lowering calls and returns: calls, the allocations of newobj, newarr and box, the type tests
// and unbox.any that call the runtime's assignability check, and ldvirtftn's slot lookup. A call that a later pass
// removes leaves only a store and a load outside the loop. A throw never returns, so nothing is live after it.
internal sealed class CallingInstructionClassifier : ICallingInstructionClassifier
{
    public static CallingInstructionClassifier Instance { get; } = new();

    private CallingInstructionClassifier()
    {
    }

    public bool Calls(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.CallIndirect or
            CilOperation.NewObject or CilOperation.NewArray or CilOperation.Box or CilOperation.CastClass or
            CilOperation.IsInstance or CilOperation.UnboxAny or CilOperation.LoadVirtualFunction;
    }
}
