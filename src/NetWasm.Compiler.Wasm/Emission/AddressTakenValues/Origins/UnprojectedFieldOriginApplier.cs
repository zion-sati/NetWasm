// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

// Scalars have no fields: a field access of their address is an escape like any other use of it.
internal sealed class UnprojectedFieldOriginApplier : IFieldOriginApplier
{
    public bool Apply(AddressOriginScan scan, CilInstruction instruction, List<ImmutableHashSet<int>> origins) => false;
}
