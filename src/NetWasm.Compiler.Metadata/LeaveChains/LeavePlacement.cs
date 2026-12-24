// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.LeaveChains;

// Where the added leaves go among the body's instructions: by the offset of the instruction each comes before, the leaves
// added there (an inner scope's before an outer one's); the new index of each original instruction; the new index of
// each added leave; the index of the first added leave at each offset; and the new body's length.
internal sealed record LeavePlacement(
    IReadOnlyDictionary<int, ChainStep[]> AddedAt,
    IReadOnlyDictionary<int, int> Starts,
    IReadOnlyDictionary<ChainStep, int> AddedIndices,
    IReadOnlyDictionary<int, int> AddedBases,
    int Length);
