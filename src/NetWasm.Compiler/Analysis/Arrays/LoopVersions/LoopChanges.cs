// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// The locals a loop may change: its index, those its blocks store and those whose address the method takes.
internal sealed record LoopChanges(int Index, IReadOnlyDictionary<int, int> Stored, IReadOnlySet<int> Exposed)
{
    // Whether the local holds one value through the loop, so a test before the loop can rest on it.
    public bool LeavesAlone(int local) => local != Index && !Stored.ContainsKey(local) && !Exposed.Contains(local);
}
