// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;

internal interface ILoopRootPublicationEmitter
{
    // Writes the root slots planned for the loop, which begins next; nothing for a loop without any.
    void Emit(IWasmInstructionWriter code, StructuredRegion loop, MethodEmissionContext context);
}
