// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Ranges;

// An edge, and the last block the walk's paths to its two ends share.
internal readonly record struct WalkedEdge(int From, int To, int Shared);

// A depth-first walk: the blocks in the order it enters and leaves them, the edges by which it reaches a block again while
// inside it, and the others whose ends one root leads to.
internal sealed record BlockWalk(ImmutableArray<int> Entered, ImmutableArray<int> Left,
    IReadOnlySet<(int From, int To)> BackEdges, IReadOnlyList<WalkedEdge> OtherEdges);
