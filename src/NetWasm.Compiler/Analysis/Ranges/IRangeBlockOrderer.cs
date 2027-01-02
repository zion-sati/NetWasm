// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IRangeBlockOrderer
{
    // The blocks walked, in the order to run them.
    ImmutableArray<int> Order(BlockWalk walk);
}
