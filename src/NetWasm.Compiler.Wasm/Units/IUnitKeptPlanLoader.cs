// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitKeptPlanLoader
{
    // The plans of the compile kept for a location, where they are of this one, or none.
    ImmutableArray<ReadOnlyMemory<byte>> Load(string location, Guid compile);
}
