// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DelegateAdapter;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal sealed class ObjectArrayDelegateAdapterIntrinsicEmitter(
    IDelegateAdapterPlanReader plans,
    IRootPublicationEmitter roots,
    IDelegateAdapterUnsupportedEmitter unsupported,
    IDelegateAdapterAllocationEmitter allocation,
    IDelegateAdapterFieldsEmitter fields) : IRuntimeIntrinsicEmitter
{
    private readonly IDelegateAdapterPlanReader _plans = plans ??
        throw new ArgumentNullException(nameof(plans));
    private readonly IRootPublicationEmitter _roots = roots ??
        throw new ArgumentNullException(nameof(roots));
    private readonly IDelegateAdapterUnsupportedEmitter _unsupported = unsupported ??
        throw new ArgumentNullException(nameof(unsupported));
    private readonly IDelegateAdapterAllocationEmitter _allocation = allocation ??
        throw new ArgumentNullException(nameof(allocation));
    private readonly IDelegateAdapterFieldsEmitter _fields = fields ??
        throw new ArgumentNullException(nameof(fields));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        var plan = _plans.Read(request);

        _roots.Emit(request.Instruction, code);
        if (!plan.IsSupported)
        {
            _unsupported.Emit(request, code, plan);
            return;
        }
        _allocation.Emit(request, code, plan);
        _fields.Emit(request, code, plan);
    }
}
