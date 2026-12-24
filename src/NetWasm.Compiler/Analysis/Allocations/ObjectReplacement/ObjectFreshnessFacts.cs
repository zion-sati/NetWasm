// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// The locals that hold the objects, each with its place in a freshness state; the stores that put a new object in one,
// by instruction, with the allocation's number; and the loads of the locals.
internal sealed record ObjectFreshnessFacts(
    IReadOnlyDictionary<int, int> Slots,
    IReadOnlyDictionary<int, (int Local, int Allocation)> AllocationStores,
    IReadOnlySet<int> Loads);
