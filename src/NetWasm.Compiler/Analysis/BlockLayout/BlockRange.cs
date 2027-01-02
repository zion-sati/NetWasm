// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// Blocks entered through the first of them, by their first and last: a method's, or those of a protected block, a filter or
// a handler, with the exception regions among them.
internal sealed record BlockRange(int First, int Last, ImmutableArray<RegionSpan> Regions);
