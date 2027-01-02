// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;

internal interface IPackedSimdShuffleIndexChecker
{
    // Fails as upstream does when any lane of the vector argument is past the 32 lanes of a pair of vectors.
    void Check(PackedSimdLowering lowering, IWasmInstructionWriter code, int argument);
}
