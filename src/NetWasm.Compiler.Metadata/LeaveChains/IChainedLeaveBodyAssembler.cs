// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface IChainedLeaveBodyAssembler
{
    // The body with its leaves chained as the plan says.
    ChainedLeaveBody Assemble(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions, ChainPlan plan);
}
