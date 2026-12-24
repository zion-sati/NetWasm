// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface ILeaveChainPlanner
{
    // The plan to chain the body's leaves, or null when it has no leave to chain.
    ChainPlan? Plan(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions);
}
