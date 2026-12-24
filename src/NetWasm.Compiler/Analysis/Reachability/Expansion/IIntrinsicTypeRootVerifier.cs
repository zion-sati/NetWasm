// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal interface IIntrinsicTypeRootVerifier
{
    // The roots grown across the closure's expansions are the roots planned afresh from all it has reached.
    void Verify(ReachabilitySession session, RuntimeIntrinsicTypeRootPlan grown);
}
