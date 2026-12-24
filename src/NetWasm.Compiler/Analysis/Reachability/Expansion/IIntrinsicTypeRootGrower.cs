// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal interface IIntrinsicTypeRootGrower
{
    // Plans what the methods, types, handle seeds and allocated types reached since the last plan add to the roots.
    RuntimeIntrinsicTypeRootPlan Grow(ReachabilitySession session, RuntimeIntrinsicTypeRoots known);
}
