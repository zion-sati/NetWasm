// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability;

// Adds the catch types of the handlers that can run to the closure.
internal interface IReachableCatchTypeApplier
{
    void Apply(ReachabilitySession session, ImmutableArray<CilExceptionRegion> regions);
}
