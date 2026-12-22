// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal interface IDelegateExceptionExpander
{
    // Adds the exceptions combining delegates can throw, once a delegate is allocated.
    void Expand(ReachabilitySession session);
}
