// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal interface ISharedArrayRooter
{
    // Roots what GetType of a shared array needs, for the shared array types among those allocated.
    void Root(ReachabilitySession session, IEnumerable<CliTypeIdentity> plannedAllocatedTypes);
}
