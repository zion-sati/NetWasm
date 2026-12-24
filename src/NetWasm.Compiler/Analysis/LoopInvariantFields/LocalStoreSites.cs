// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LoopInvariantFields;

// Where a body stores its locals: each stored local's stores, each instruction's block by offset, and what dominates each block.
internal sealed record LocalStoreSites(
    ImmutableDictionary<int, ImmutableArray<CilInstruction>> Stores,
    ImmutableDictionary<int, int> Blocks,
    DominatorTree Dominators);
