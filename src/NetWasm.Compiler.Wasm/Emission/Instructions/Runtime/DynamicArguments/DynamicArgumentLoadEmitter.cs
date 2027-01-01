// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.MemberExecution;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;

// The number in a box that passed the check, as the parameter's type. Where a narrower number can be in it, the box's type picks
// how it is loaded and converted, and the temporary of the parameter's kind takes it from each case.
internal sealed class DynamicArgumentLoadEmitter(
    IAcceptedArgumentTypeFinder accepted,
    IBoxedTypeIdEmitter typeIds,
    IBoxPayloadAddressEmitter payloads,
    ITargetLayout layouts,
    IValueLayoutProvider values,
    INumberConversionEmitter conversions,
    IValueTemporaryStoreEmitter storedTemporaries,
    IValueTemporaryLoadEmitter loadedTemporaries,
    IKeyedDispatchEmitter keyedDispatch) : IDynamicArgumentLoadEmitter
{
    private readonly IAcceptedArgumentTypeFinder _accepted = accepted ?? throw new ArgumentNullException(nameof(accepted));
    private readonly IBoxedTypeIdEmitter _typeIds = typeIds ?? throw new ArgumentNullException(nameof(typeIds));
    private readonly IBoxPayloadAddressEmitter _payloads = payloads ?? throw new ArgumentNullException(nameof(payloads));
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly INumberConversionEmitter _conversions = conversions ?? throw new ArgumentNullException(nameof(conversions));
    private readonly IValueTemporaryStoreEmitter _storedTemporaries = storedTemporaries ?? throw new ArgumentNullException(nameof(storedTemporaries));
    private readonly IValueTemporaryLoadEmitter _loadedTemporaries = loadedTemporaries ?? throw new ArgumentNullException(nameof(loadedTemporaries));
    private readonly IKeyedDispatchEmitter _keyedDispatch = keyedDispatch ?? throw new ArgumentNullException(nameof(keyedDispatch));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, CliTypeIdentity parameter)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(parameter);
        var types = _accepted.Find(parameter);
        // Nothing narrower can be in the box, so the value is loaded in place.
        if (types.Length == 1)
        {
            EmitLoad(code, request.Instruction.Context, types[0].Stored);
            return;
        }
        EmitCases(code, request.Instruction.Context, parameter.StackKind, types, 1);
        _loadedTemporaries.Emit(code, request.Instruction.Context, parameter.StackKind);
    }

    // The parameter's own storage, the first, needs no test: the check let nothing else through.
    private void EmitCases(IWasmInstructionWriter code, MethodEmissionContext context, CliValueKind target, ImmutableArray<AcceptedArgumentType> types, int at)
    {
        if (at == types.Length)
        {
            EmitConverted(code, context, target, types[0].Stored);
            return;
        }
        _keyedDispatch.Emit(code, new NumberMembership(
            types[at].TypeIds,
            whenIn: () => EmitConverted(code, context, target, types[at].Stored),
            whenOut: () => EmitCases(code, context, target, types, at + 1),
            loadKey: writer => _typeIds.Emit(writer, context.ObjectTemporary)));
    }

    private void EmitConverted(IWasmInstructionWriter code, MethodEmissionContext context, CliValueKind target, CliTypeIdentity stored)
    {
        EmitLoad(code, context, stored);
        _conversions.Emit(code, stored, target);
        _storedTemporaries.Emit(code, context, target);
    }

    private void EmitLoad(IWasmInstructionWriter code, MethodEmissionContext context, CliTypeIdentity stored)
    {
        _payloads.Emit(code, context.ObjectTemporary, stored);
        ManagedMemoryEmitter.EmitLoadByType(code, _layouts.Target, 0, stored, _values.GetValueLayout(stored).Size, scratch: context.VectorScratch);
    }
}
