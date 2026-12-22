// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface IExceptionScopeFinder
{
    // The scopes of the regions. Blocks are nested or apart (ECMA-335 II.19), so one stack sweep finds the parents.
    ExceptionScopes Find(ImmutableArray<CilExceptionRegion> regions);
}
