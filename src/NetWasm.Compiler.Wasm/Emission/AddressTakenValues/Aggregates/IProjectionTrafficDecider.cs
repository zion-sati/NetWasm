// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal interface IProjectionTrafficDecider
{
    // Whether enough accesses project the lanes of an aggregate for promoting it to pay at run time.
    bool Decide(int projections, int lanes);
}
