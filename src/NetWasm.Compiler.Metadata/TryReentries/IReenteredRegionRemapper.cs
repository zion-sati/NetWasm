// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface IReenteredRegionRemapper
{
    // The regions at their offsets in the lowered body, each entry point outside the try it enters and inside every
    // block enclosing that try.
    ImmutableArray<CilExceptionRegion> Remap(
        ImmutableArray<CilExceptionRegion> regions,
        TryEntryPlan plan,
        TryEntryPlacement placement);
}
