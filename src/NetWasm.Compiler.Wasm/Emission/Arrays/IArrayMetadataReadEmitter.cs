// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface IArrayMetadataReadEmitter
{
    // Reads the length and the data address of the array in the reference local, which is not null, into the slot's snapshot.
    void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int reference, ArrayMetadataSnapshotLocals snapshot);
}
