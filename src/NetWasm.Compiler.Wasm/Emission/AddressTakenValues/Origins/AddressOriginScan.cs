// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

// What scanning a method's blocks for the addresses of its promotable locals has found so far: the locals still
// promotable, the ones an address escaped from, and the calls that need their locals synchronized.
internal sealed class AddressOriginScan(Dictionary<int, CliTypeIdentity> promoted)
{
    public Dictionary<int, CliTypeIdentity> Promoted { get; } = promoted ?? throw new ArgumentNullException(nameof(promoted));

    public HashSet<int> Rejected { get; } = [];

    public Dictionary<int, PendingCallSynchronization> Synchronizations { get; } = [];

    // The field accesses through the tracked locals' addresses, by instruction offset.
    public Dictionary<int, AddressTakenAggregateProjection> Projections { get; } = [];
}
