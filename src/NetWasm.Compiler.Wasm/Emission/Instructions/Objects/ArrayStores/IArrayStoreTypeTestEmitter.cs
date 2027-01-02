// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;

internal interface IArrayStoreTypeTestEmitter
{
    // Leaves whether an array holds the value in the local, an object whose type is not the array's element type.
    // emitElementTypeId leaves the array's element type id.
    void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int valueLocal, Action emitElementTypeId);
}
