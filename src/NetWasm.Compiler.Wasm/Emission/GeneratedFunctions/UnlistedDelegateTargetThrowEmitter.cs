// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// Only code that breaks the type system makes such a delegate, so it stops the program.
internal sealed class UnlistedDelegateTargetThrowEmitter(IImplicitExceptionEmitter exceptions) : IUnlistedDelegateTargetEmitter
{
    private readonly IImplicitExceptionEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));

    public void Emit(IWasmInstructionWriter code, DelegateDispatch dispatch, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(functionIndices);
        _exceptions.Emit(code, ManagedExceptionKind.DispatchMiss, functionIndices.ManagedThrowFunction);
    }
}
