// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

internal interface IByRefFieldOriginApplier
{
    // What a field load, store or address does to the stack of addresses; false for any other instruction.
    bool Apply(ByRefOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<ByRefOrigin>> origins);
}
