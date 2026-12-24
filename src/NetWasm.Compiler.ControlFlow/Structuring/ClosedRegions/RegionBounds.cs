// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;

// Where a region may lie and end: the join its edges out go to, the blocks it may hold, and the terminals its edges may
// go to besides.
internal sealed record RegionBounds(int? Join, ImmutableHashSet<int> Allowed, ImmutableHashSet<int> Terminals);
