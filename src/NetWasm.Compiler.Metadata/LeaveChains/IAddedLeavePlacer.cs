// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface IAddedLeavePlacer
{
    // Each added leave sits at the end of its scope, before the instruction that follows the scope; where nested scopes end
    // at one offset, an inner scope's leaves come before an outer one's, so each lies inside its own scope and outside the
    // scopes within it.
    LeavePlacement Place(ImmutableArray<CilInstruction> instructions, ChainPlan plan);
}
