// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal interface IPromotableAggregateDecider
{
    // Whether a value of this layout may live in integer lanes.
    bool Decide(ValueLayout layout);
}
