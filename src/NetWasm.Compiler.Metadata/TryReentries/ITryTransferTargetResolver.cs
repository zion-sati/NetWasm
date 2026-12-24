// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface ITryTransferTargetResolver
{
    // Where a transfer from `source` to an original offset goes in the lowered body: the entry point of the outermost
    // try starting there that the source is outside, or the instruction itself.
    int Resolve(TryEntryPlan plan, TryEntryPlacement placement, CodeRange source, int target);
}
