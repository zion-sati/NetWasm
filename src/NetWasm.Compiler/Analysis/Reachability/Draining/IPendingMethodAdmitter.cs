// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal interface IPendingMethodAdmitter
{
    // Takes the methods queued, records them as reached and gathers the requests to analyze them.
    void Admit(ReachabilitySession session, ImmutableArray<ReachableMethodRequest>.Builder requests);
}
