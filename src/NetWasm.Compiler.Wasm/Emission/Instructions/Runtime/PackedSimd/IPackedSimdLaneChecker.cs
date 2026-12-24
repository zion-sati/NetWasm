// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

internal interface IPackedSimdLaneChecker
{
    // Fails as upstream does when the lane index argument is outside the vector.
    void Check(PackedSimdLowering lowering, IWasmInstructionWriter code, int argument);
}
