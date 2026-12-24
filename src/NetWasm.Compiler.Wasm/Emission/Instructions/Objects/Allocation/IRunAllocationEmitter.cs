// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;

// Allocates an object into the object temporary by bumping its run inline, throwing when memory is exhausted; the
// instruction's roots are published only where the bump falls back to the collector.
internal interface IRunAllocationEmitter
{
    void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, ObjectLayout layout);
}
