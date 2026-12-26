// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal interface IMemberDispatchTargetExpander
{
    // Reaches every method a virtual member can run on the types allocated so far, and answers them by receiver.
    ImmutableArray<DispatchTargetModel> Expand(ReachabilitySession session, MethodInstanceModel member);
}
