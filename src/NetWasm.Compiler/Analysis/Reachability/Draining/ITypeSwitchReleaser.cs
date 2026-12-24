// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal interface ITypeSwitchReleaser
{
    // Adds what the comparisons with typeof held back, for those whose type's Type object the closure can now make.
    void Release(ReachabilitySession session);
}
