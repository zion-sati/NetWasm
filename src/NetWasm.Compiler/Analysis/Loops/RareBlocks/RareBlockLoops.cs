// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// A body's branches and the loops in it whose rare blocks can go behind them.
internal sealed record RareBlockLoops(MethodBranchLayout Layout, ImmutableArray<RareBlockLoop> Loops);
