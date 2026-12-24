// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Writes the checks that precede an integer vector division: a zero divisor throws, and so does MinValue / -1.
internal interface ISimdVectorDivisionChecks
{
    void Check(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, SimdLane lane);
}
