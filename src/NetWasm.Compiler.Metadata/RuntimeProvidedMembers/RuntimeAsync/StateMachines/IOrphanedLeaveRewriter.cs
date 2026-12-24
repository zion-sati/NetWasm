// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IOrphanedLeaveRewriter
{
    // Makes each leave that no region encloses a branch: the catch it left is gone.
    void Rewrite(List<CilBodyElement> elements, ImmutableArray<CilBodyRegion> regions);
}
