// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IInstructionStackEffectResolver
{
    // How many values an instruction pops and pushes, or null for one this does not follow.
    (int Pops, int Pushes)? Resolve(CilInstruction instruction);
}

// An instruction's pops and pushes for the emitter's stack walks (the return buffer's address walk, the frame address
// escape walk): the table's (CilStackEffects) first, then a call's, callvirt's or newobj's from the method it names, by
// instance or by token (a definition's signature counts the same as any of its instances'). Analysis'
// StackEffectResolver answers the same question above this assembly, where a call it cannot resolve counts as unknown;
// one contract for both waits for the stack-effect walks' move to a shared layer.
internal sealed class InstructionStackEffectResolver(IMethodRepository methods) : IInstructionStackEffectResolver
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public (int Pops, int Pushes)? Resolve(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (CilStackEffects.Of(instruction) is { } effect) return effect;
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject)) return null;
        // A call names its method by instance or by token; any other operand is a decoder fault, rejected with the frame
        // planner's diagnostic.
        var (signature, isStatic) = instruction.Operand switch
        {
            CilOperand.MethodInstance { Value: var called } => (called.Signature, called.Definition.IsStatic),
            CilOperand.Entity { Key: var key } => Signature(_methods.GetMethod(key)),
            _ => throw new InvalidOperationException(instruction.Operation == CilOperation.NewObject
                ? "constructor has no method operand"
                : "call has no method operand"),
        };
        var parameters = signature.ParameterTypes.Length;
        return instruction.Operation == CilOperation.NewObject
            ? (parameters, 1)
            : (parameters + (isStatic ? 0 : 1), signature.ReturnType == CliValueKind.Void ? 0 : 1);
    }

    private static (MethodSignatureModel Signature, bool IsStatic) Signature(MethodDefinitionModel method) =>
        (method.Signature, method.IsStatic);
}
