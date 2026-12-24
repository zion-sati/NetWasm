// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

internal interface IPackedSimdLaneMasker
{
    // Pushes a mask with every bit of the indexed lane set and the rest clear.
    void Mask(PackedSimdLowering lowering, IWasmInstructionWriter code, int indexArgument);
}
