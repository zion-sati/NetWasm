// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;

// A closed region: whether it reaches the join, and its blocks, none when it is the transfer to the join or a terminal
// alone.
internal sealed record ClosedRegion(bool ReachesJoin, IReadOnlySet<int> Blocks);
