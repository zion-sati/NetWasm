// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// What each block starts from and what each exception region's handler may, by index: for every local that holds the
// objects, the allocation it holds the newest object of, or Stale. One not yet reached has no state.
internal sealed class ObjectFreshnessStates
{
    // Null, or an older object.
    internal const int Stale = -1;

    internal Dictionary<int, int[]> Blocks { get; } = [];

    internal Dictionary<int, int[]> Handlers { get; } = [];
}
