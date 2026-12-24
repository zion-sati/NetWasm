// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface IGroupEndFinder
{
    // Where the group each scope belongs to ends: the end of the last handler of the try it is, or of the try its handler
    // belongs to.
    IReadOnlyDictionary<ScopeRange, int> Find(ImmutableArray<CilExceptionRegion> regions);
}
