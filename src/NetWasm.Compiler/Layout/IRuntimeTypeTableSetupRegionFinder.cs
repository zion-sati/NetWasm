// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal interface IRuntimeTypeTableSetupRegionFinder
{
    // The bytes of the type table at the address that only the runtime's setup reads.
    ImmutableArray<MemoryRegion> Find(int address, ImmutableArray<byte> table, bool readsFacts, bool readsInterfaces);
}
