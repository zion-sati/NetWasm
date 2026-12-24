// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal interface IDelegateAdapterExpander
{
    // Adds the object array delegate adapters of the factories reached since the last expansion.
    void Expand(ReachabilitySession session);
}
