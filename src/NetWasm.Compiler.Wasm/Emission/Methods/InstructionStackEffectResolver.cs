// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// An instruction's pops and pushes for the emitter's stack walks (the return buffer's address walk, the frame address
// escape walk): the table's (CilStackEffects) first, then a call's, callvirt's or newobj's from the method it names, by
// instance or by token (a definition's signature counts the same as any of its instances'). Analysis'
// StackEffectResolver is the same contract's other strategy, above this assembly, where a call it cannot resolve
// counts as unknown.
internal sealed class InstructionStackEffectResolver(IMethodRepository methods) : IStackEffectResolver
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public (int Pops, int Pushes)? Resolve(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (CilStackEffects.Of(instruction) is { } effect) return effect;
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject)) return null;
        // A call names its method by instance or by token; any other operand is a decoder fault, rejected with the frame
        // planner's diagnostic.
        return instruction.Operand switch
        {
            CilOperand.MethodInstance { Value: var called } => called.CallStackEffect(instruction.Operation),
            CilOperand.Entity { Key: var key } => _methods.GetMethod(key).CallStackEffect(instruction.Operation),
            _ => throw new InvalidOperationException(instruction.Operation == CilOperation.NewObject
                ? "constructor has no method operand"
                : "call has no method operand"),
        };
    }
}
