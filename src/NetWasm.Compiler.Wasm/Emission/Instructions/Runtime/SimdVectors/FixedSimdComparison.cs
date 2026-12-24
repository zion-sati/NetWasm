// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// The comparison its intrinsic is named for.
internal sealed class FixedSimdComparison(SimdComparison comparison) : ISimdComparisonSelector
{
    public SimdComparison Select(RuntimeIntrinsicEmissionRequest request) => comparison;
}
