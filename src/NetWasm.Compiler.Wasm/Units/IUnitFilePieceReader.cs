// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitFilePieceReader
{
    // A file's bytes in pieces, so no array holds all of a large one.
    ImmutableArray<ReadOnlyMemory<byte>> Read(string path);
}
