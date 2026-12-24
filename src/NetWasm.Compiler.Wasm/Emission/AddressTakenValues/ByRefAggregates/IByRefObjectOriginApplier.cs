// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

internal interface IByRefObjectOriginApplier
{
    // What a load or store of a whole value through an address does; false for any other instruction.
    bool Apply(ByRefOriginScan scan, StructuredMethodHeader header, CilInstruction instruction,
        List<ImmutableHashSet<ByRefOrigin>> origins);
}
