// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// Chooses which comparison a comparison emitter applies to the vectors of a request.
internal interface ISimdComparisonSelector
{
    SimdComparison Select(RuntimeIntrinsicEmissionRequest request);
}
