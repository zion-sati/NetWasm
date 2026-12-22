// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

// A promoted lane adds a live target value and call-boundary synchronization: two direct projections a lane pay
// for them. This is an execution amortization guard, not a size policy.
internal sealed class ProjectionTrafficDecider : IProjectionTrafficDecider
{
    public bool Decide(int projections, int lanes) => projections >= lanes * 2;
}
