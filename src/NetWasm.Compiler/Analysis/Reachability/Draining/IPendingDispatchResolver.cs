// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal interface IPendingDispatchResolver
{
    // Resolves the queued dispatches against their receivers and visits the targets.
    DispatchResolutionCount Resolve(ReachabilitySession session);
}
