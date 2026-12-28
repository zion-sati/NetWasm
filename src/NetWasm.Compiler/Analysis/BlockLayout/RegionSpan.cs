// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// The blocks of exception regions that stand together, with the block before them, which they are entered from. Its parts,
// the protected blocks, filters and handlers, keep their places, as does a block of none.
internal sealed record RegionSpan(int First, int Last, ImmutableArray<BlockRange> Parts);
