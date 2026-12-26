// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;

internal interface IBlockFrameAddressEmitter
{
    // Sets the locals that hold a frame address only the block uses.
    void Emit(IWasmInstructionWriter code, MethodEmissionContext context, StructuredBlockId block);
}
