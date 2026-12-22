// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

// A target that runs a type's initializer runs it first; a target with its own code for a dispatched receiver emits that,
// and any other is called.
internal sealed class DispatchTargetEmitter(
    IMethodInitializationTriggerClassifier initializationTriggers,
    IStaticInitializationEmitter initialization,
    IDispatchIntrinsicEmitterFinder intrinsics,
    IDispatchTargetCallEmitter calls) : IDispatchTargetEmitter
{
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers =
        initializationTriggers ?? throw new ArgumentNullException(nameof(initializationTriggers));
    private readonly IStaticInitializationEmitter _initialization =
        initialization ?? throw new ArgumentNullException(nameof(initialization));
    private readonly IDispatchIntrinsicEmitterFinder _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IDispatchTargetCallEmitter _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public void Emit(DispatchCall call, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(target);
        if (_initializationTriggers.Classify(target.Method.Definition))
        {
            _initialization.Emit(new(target.Method.Definition.DeclaringType,
                target.Method.DeclaringType, call.Request.Instruction.Target.StaticInitializerGuards,
                IsMethodInvocation: true), code, functionIndices);
        }
        if (_intrinsics.Find(target.Method.Definition.Key) is { } intrinsic)
            intrinsic.Emit(call.Request, target, code, functionIndices);
        else
            _calls.Emit(call, target, code, functionIndices);
    }
}
