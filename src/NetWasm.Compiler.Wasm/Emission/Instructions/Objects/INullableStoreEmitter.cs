// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal interface INullableStoreEmitter
{
    // Stores the boxed value the source local holds into the zeroed Nullable<T> at the target's address, which a null
    // leaves as it is. A box of any type but the underlying one is an InvalidCastException.
    void Emit(IWasmInstructionWriter code, MethodEmissionContext context, Action<IWasmInstructionWriter> target,
        int sourceLocal, CliTypeIdentity underlyingType);
}
