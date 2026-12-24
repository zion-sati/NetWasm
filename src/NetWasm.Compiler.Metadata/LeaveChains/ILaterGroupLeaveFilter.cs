// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface ILaterGroupLeaveFilter
{
    // The leaves but those whose hop to the end of a scope would pass a later try/catch or try/finally in that scope: they
    // keep their target, as the structurer keeps a group's continuation local only up to its next sibling, so a hop over
    // one leaves the group as the original leave did, with a second exit beside it.
    IReadOnlyDictionary<int, LeaveExit> Filter(
        IReadOnlyDictionary<int, LeaveExit> exits,
        ExceptionScopes scopes,
        ImmutableArray<CilExceptionRegion> regions);
}
