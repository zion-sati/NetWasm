// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

internal interface IFieldOriginApplier
{
    // What a field load or store does to the stack of addresses; false for an instruction it has no rule for.
    bool Apply(AddressOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<int>> origins);
}
