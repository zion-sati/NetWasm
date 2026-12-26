// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.MemberExecution;

// The object is the argument array's from then on, so it stays rooted for the call, references in its value included.
internal sealed class MemberNullableArgumentEmitter(
    INullableTypeResolver nullableTypes,
    IMemberArgumentSlotEmitter slots,
    IMemberObjectAllocator allocator,
    IBoxPayloadAddressEmitter payloads,
    INullableStoreEmitter nullableStores,
    ITargetLayout layouts,
    IReferenceWriteBarrierEmitter writeBarrier) : IMemberNullableArgumentEmitter
{
    private static readonly CliTypeIdentity ObjectType = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    private readonly INullableTypeResolver _nullableTypes = nullableTypes ??
        throw new ArgumentNullException(nameof(nullableTypes));
    private readonly IMemberArgumentSlotEmitter _slots = slots ??
        throw new ArgumentNullException(nameof(slots));
    private readonly IMemberObjectAllocator _allocator = allocator ??
        throw new ArgumentNullException(nameof(allocator));
    private readonly IBoxPayloadAddressEmitter _payloads = payloads ??
        throw new ArgumentNullException(nameof(payloads));
    private readonly INullableStoreEmitter _nullableStores = nullableStores ??
        throw new ArgumentNullException(nameof(nullableStores));
    private readonly ITargetLayout _layouts = layouts ??
        throw new ArgumentNullException(nameof(layouts));
    private readonly IReferenceWriteBarrierEmitter _writeBarrier = writeBarrier ??
        throw new ArgumentNullException(nameof(writeBarrier));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, int argumentsLocal,
        IReadOnlyList<CliTypeIdentity> parameters)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(parameters);
        for (var index = 0; index < parameters.Count; index++)
        {
            if (_nullableTypes.Resolve(parameters[index]) is { } underlying)
            {
                EmitArgument(request, code, argumentsLocal, index, parameters[index], underlying);
            }
        }
    }

    private void EmitArgument(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, int argumentsLocal,
        int index, CliTypeIdentity nullable, CliTypeIdentity underlying)
    {
        var context = request.Instruction.Context;
        var holder = request.Local(0, CliValueKind.ManagedReference);
        _allocator.Allocate(request, code, nullable, holder, rooted: false);
        _slots.Emit(code, argumentsLocal, index);
        ManagedMemoryEmitter.EmitReferenceLoad(code, _layouts.Target, 0);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)context.ObjectTemporary)));
        _nullableStores.Emit(code, context, writer => _payloads.Emit(writer, holder, nullable), context.ObjectTemporary, underlying);
        _slots.Emit(code, argumentsLocal, index);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)holder)));
        ManagedMemoryEmitter.EmitStoreByType(code, _layouts.Target, 0, ObjectType, _layouts.Target.ObjectReferenceSize);
        _writeBarrier.Emit(request.Instruction, code, argumentsLocal, ObjectType);
    }
}
