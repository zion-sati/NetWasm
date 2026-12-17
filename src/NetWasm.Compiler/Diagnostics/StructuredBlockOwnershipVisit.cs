// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Diagnostics;

// An owner occurrence of a block at its place, with the place of the block's first owner when this one is not the
// first. A place is spelled out when its path is read.
internal sealed record StructuredBlockOwnershipVisit(
    int BlockIndex,
    StructuredBlockOwnershipPath Place,
    StructuredBlockOwnershipPath? FirstPlace)
{
    public string Path => Place.ToString();

    public string? FirstPath => FirstPlace?.ToString();
}
