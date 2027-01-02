// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// A segment's place in a manifest being written, with the queries its listed units ask (<see cref="UnitQueryBits"/>) and the
/// values of its numbers, none where they are what the segment holds (<see cref="UnitSegmentNumbers"/>).
/// </summary>
internal readonly record struct UnitManifestSegment(int Sequence, int UnitsAtWrite, long Length, int QueryCount, byte[] AskedQueries, byte[] Numbers)
{
    // The compile that wrote the segment.
    public Guid Compile { get; init; }
}
