// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal interface ISharedObjectDispatchExpander
{
    // Reaches CoreLib's shared body for each virtual call on object with as many targets as the preset shares at.
    void Expand(ReachabilitySession session);
}
