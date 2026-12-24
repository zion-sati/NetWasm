// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

internal interface IPackedSimdLaneSelector
{
    // Pushes the vector with the indexed lane's bytes moved to lane 0.
    void Select(PackedSimdLowering lowering, IWasmInstructionWriter code, int vectorArgument, int indexArgument);
}
