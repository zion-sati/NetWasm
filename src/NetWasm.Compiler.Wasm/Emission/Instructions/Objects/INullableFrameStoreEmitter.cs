// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal interface INullableFrameStoreEmitter
{
    // Makes the Nullable<T> of the source local, a null or its value's box, at the offset in the value frame, and leaves
    // its address in the object temporary.
    void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int frameOffset, int sourceLocal,
        CliTypeIdentity nullableType, CliTypeIdentity underlyingType);
}
