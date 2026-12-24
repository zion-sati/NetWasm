// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// How a conditional block splits: its arms, where they rejoin, the blocks the join analysis saw, and whether the arms
// overlap so that the branch must be structured as a dispatcher.
internal sealed record PlannedBranch(ConditionalArms Arms, int? Join, ImmutableHashSet<int> AnalysisBlocks, bool Overlaps);
