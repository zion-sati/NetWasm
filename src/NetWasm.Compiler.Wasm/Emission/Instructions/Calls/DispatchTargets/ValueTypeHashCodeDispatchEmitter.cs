// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal sealed class ValueTypeHashCodeDispatchEmitter(ITargetLayout layouts, IValueTypeHashCodeEmitter emitter) : IDispatchIntrinsicEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IValueTypeHashCodeEmitter _emitter = emitter ?? throw new ArgumentNullException(nameof(emitter));

    public void Emit(CallEmissionRequest request, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(target);
        _emitter.Emit(
            new(request, RuntimeIntrinsic.ValueTypeGetHashCode, target.ReceiverType, _layouts.Target, functionIndices),
            code, target.ReceiverType, CliValueKind.ManagedReference);
    }
}
