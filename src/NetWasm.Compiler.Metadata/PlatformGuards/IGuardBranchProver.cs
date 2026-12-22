// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal interface IGuardBranchProver
{
    // Follows the false value from the call at start and adds to branches the way each branch it decides goes.
    void Prove(ImmutableArray<RawCilInstruction> raw, int start, byte[] bytes,
        IReadOnlyDictionary<int, HashSet<int>> predecessors, IDictionary<int, int> branches);
}
