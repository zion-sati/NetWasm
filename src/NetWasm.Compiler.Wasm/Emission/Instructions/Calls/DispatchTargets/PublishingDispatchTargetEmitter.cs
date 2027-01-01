// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

// Publishes the call's roots ahead of a target that may collect, where the call has left them to its targets.
internal sealed class PublishingDispatchTargetEmitter(IDispatchTargetEmitter inner, IRootPublicationEmitter roots) : IDispatchTargetEmitter
{
    private readonly IDispatchTargetEmitter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IRootPublicationEmitter _roots = roots ?? throw new ArgumentNullException(nameof(roots));

    public void Emit(DispatchCall call, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(target);
        var instruction = call.Request.Instruction;
        if (call.Request.LeavesRootsToTargets &&
            !instruction.Context.RootMap.Safepoints[instruction.Instruction.Offset].IdleTargets.Contains(target.Method.CanonicalName))
        {
            _roots.Emit(instruction, code);
        }
        _inner.Emit(call, target, code, functionIndices);
    }
}
