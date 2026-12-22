// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Adds each variable to the live sets of the recorded positions its range covers.
internal interface ILiveRangeMarker
{
    void Mark(IReadOnlyList<IReadOnlyList<int>> predecessors, VariableTouches touches,
        IEnumerable<KeyValuePair<int, IReadOnlyList<int>>> reads, IReadOnlyDictionary<int, HashSet<int>> liveAfter);
}
