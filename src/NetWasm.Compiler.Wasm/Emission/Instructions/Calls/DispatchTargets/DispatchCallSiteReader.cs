// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal sealed class DispatchCallSiteReader : IDispatchCallSiteReader
{
    public DispatchCallSiteModel Read(InstructionEmissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        // A call dispatches too when it names a method that depends on its receiver's exact type.
        if (request.Instruction.Operation is not (CilOperation.CallVirtual or CilOperation.Call))
        {
            throw new InvalidOperationException(
                "Dispatch emission requires a call or callvirt instruction.");
        }

        var caller = request.Header.MethodInstance?.CanonicalName ??
            throw new InvalidOperationException(
                "Virtual dispatch emission requires the caller method identity.");
        var key = $"{caller}@{request.Instruction.Offset:x8}";
        return request.Target.DispatchCallSites.TryGetValue(key, out var dispatch)
            ? dispatch
            : throw new InvalidOperationException(
                $"Virtual dispatch emission requires the planned call site '{key}'.");
    }
}
