// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Where a segment's sections are, as its header gives them.</summary>
internal readonly record struct UnitSegmentLayout(
    int QueryCount, long Strings, long StringChars, long Blob, long BlobLength, long Queries, long QueryIndex, long Numbers,
    int NumberCount, long Records)
{
    // The compile that wrote the segment.
    public Guid Compile { get; init; }
}
