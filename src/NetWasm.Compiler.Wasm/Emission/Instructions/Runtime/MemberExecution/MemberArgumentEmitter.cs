// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.MemberExecution;

internal sealed class MemberArgumentEmitter(
    ITargetLayout layouts,
    IMemberArgumentSlotEmitter slots,
    IAddressInstructionEmitter addresses,
    IValueLayoutProvider values,
    IMemberReferenceCheckEmitter referenceChecks,
    IBoxPayloadAddressEmitter payloads,
    IValueTypeArgumentConventionFactory argumentConventions) : IMemberArgumentEmitter
{
    private readonly ITargetLayout _layouts = layouts ??
        throw new ArgumentNullException(nameof(layouts));
    private readonly IMemberArgumentSlotEmitter _slots = slots ??
        throw new ArgumentNullException(nameof(slots));
    private readonly IAddressInstructionEmitter _addresses = addresses ??
        throw new ArgumentNullException(nameof(addresses));
    private readonly IValueLayoutProvider _values = values ??
        throw new ArgumentNullException(nameof(values));
    private readonly IMemberReferenceCheckEmitter _referenceChecks = referenceChecks ??
        throw new ArgumentNullException(nameof(referenceChecks));
    private readonly IBoxPayloadAddressEmitter _payloads = payloads ??
        throw new ArgumentNullException(nameof(payloads));
    private readonly IValueTypeArgumentConventionFactory _argumentConventions = argumentConventions ??
        throw new ArgumentNullException(nameof(argumentConventions));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, int argumentsLocal,
        IReadOnlyList<CliTypeIdentity> parameters)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(parameters);
        for (var index = 0; index < parameters.Count; index++)
        {
            var parameter = parameters[index];
            _slots.Emit(code, argumentsLocal, index);
            ManagedMemoryEmitter.EmitReferenceLoad(code, _layouts.Target, 0);
            if (parameter.StackKind == CliValueKind.ManagedReference)
            {
                continue;
            }

            int argumentLocal = request.Instruction.Context.ObjectTemporary;
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalSet,
                WasmInstructionOperand.Unsigned((uint)argumentLocal)));
            _referenceChecks.Check(code, argumentLocal, parameter, request.Instruction.Context.ManagedThrowFunction,
                request.Instruction.Target.RuntimeImportSelection);
            if (parameter.StackKind == CliValueKind.ValueType)
            {
                // A struct goes by its box's contents (a callee that writes its parameter copies it first), its
                // address or its fields as the parameter's convention takes it. A nullable's box, which the nullable
                // argument emitter made, holds the Nullable<T> itself.
                _argumentConventions.Create(parameter).Emit(code, writer => _payloads.Emit(writer, argumentLocal, parameter), new(Scratch: request.Instruction.Context.VectorScratch));
                continue;
            }
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalGet,
                WasmInstructionOperand.Unsigned((uint)argumentLocal)));
            var valueLayout = _values.GetValueLayout(parameter);
            int payloadOffset = WasmTargetLayout.Align(
                _layouts.Target.ObjectHeaderSize,
                valueLayout.Alignment);
            _addresses.Emit(code, payloadOffset);
            _addresses.Emit(code, AddressOperation.Add);
            ManagedMemoryEmitter.EmitLoadByType(
                code,
                _layouts.Target,
                0,
                parameter,
                valueLayout.Size, scratch: request.Instruction.Context.VectorScratch);
        }
    }
}
