// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;

// Throws ArgumentException for a boxed value the parameter doesn't take.
internal sealed class DynamicArgumentCheckEmitter(
    IAcceptedArgumentTypeFinder accepted,
    IBoxedTypeIdEmitter typeIds,
    IImplicitExceptionEmitter exceptions,
    IKeyedDispatchEmitter keyedDispatch) : IDynamicArgumentCheckEmitter
{
    private readonly IAcceptedArgumentTypeFinder _accepted = accepted ?? throw new ArgumentNullException(nameof(accepted));
    private readonly IBoxedTypeIdEmitter _typeIds = typeIds ?? throw new ArgumentNullException(nameof(typeIds));
    private readonly IImplicitExceptionEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));
    private readonly IKeyedDispatchEmitter _keyedDispatch = keyedDispatch ?? throw new ArgumentNullException(nameof(keyedDispatch));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, CliTypeIdentity parameter)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(parameter);
        var context = request.Instruction.Context;
        _keyedDispatch.Emit(code, new NumberMembership(
            _accepted.Find(parameter).SelectMany(static type => type.TypeIds),
            whenIn: static () => { },
            whenOut: () => _exceptions.Emit(code, ManagedExceptionKind.Argument, context.ManagedThrowFunction),
            loadKey: writer => _typeIds.Emit(writer, context.ObjectTemporary)));
    }
}
