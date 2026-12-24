// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;

// Pushes a new object of a layout without a finalizer, or null when memory is exhausted.
internal interface IObjectAllocationCallEmitter
{
    void Emit(IWasmInstructionWriter code, ObjectAllocationPolicy policy, ObjectLayout layout);
}
