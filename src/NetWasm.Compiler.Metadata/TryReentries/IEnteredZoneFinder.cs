// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface IEnteredZoneFinder
{
    // The zones a transfer from `offset` to `target` enters: those around the target that are not around the offset.
    // `nesting` is the regions' own, or null when they have none.
    IReadOnlyList<ExceptionZone> Find(
        ImmutableArray<CilExceptionRegion> regions,
        ExceptionZoneNesting? nesting,
        int offset,
        int target);
}
