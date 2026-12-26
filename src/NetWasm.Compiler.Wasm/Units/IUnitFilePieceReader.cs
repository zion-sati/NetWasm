// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>A kept file's bytes before its stamp, in pieces, and the compile it is of.</summary>
internal readonly record struct UnitFilePieces(ImmutableArray<ReadOnlyMemory<byte>> Pieces, Guid Compile);

internal interface IUnitFilePieceReader
{
    // A stamped file's bytes in pieces, so no array holds all of a large one.
    UnitFilePieces Read(string path);
}
