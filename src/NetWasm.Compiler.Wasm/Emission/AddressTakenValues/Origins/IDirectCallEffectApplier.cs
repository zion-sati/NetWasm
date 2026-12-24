// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

internal interface IDirectCallEffectApplier
{
    // What a call does to the stack of addresses: its arguments leave it and its result enters it. A local passed by
    // address is synchronized around the call, or no longer promotable when the callee lets the address escape. False
    // when the call is not a direct call the plan knows the by-reference effects of, which leaves the stack unchanged.
    bool Apply(AddressOriginScan scan, AddressTakenPromotionRequest request, CilInstruction instruction, List<ImmutableHashSet<int>> origins);
}
