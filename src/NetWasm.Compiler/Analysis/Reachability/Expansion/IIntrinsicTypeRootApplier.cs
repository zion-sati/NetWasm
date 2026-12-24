// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal interface IIntrinsicTypeRootApplier
{
    // Adds a plan's roots to the closure.
    void Apply(ReachabilitySession session, RuntimeIntrinsicTypeRootPlan intrinsicRoots);
}
