// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IObjectFreshnessMerger
{
    // Merges a state into the one kept under the index, or keeps a copy when there is none, and says whether what is
    // kept changed. Where the two disagree on a local, it is stale.
    bool Merge(Dictionary<int, int[]> states, int index, int[] state);
}
