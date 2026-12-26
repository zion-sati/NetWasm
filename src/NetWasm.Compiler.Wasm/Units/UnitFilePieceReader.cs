// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitFilePieceReader(int pieceLength) : IUnitFilePieceReader
{
    public ImmutableArray<ReadOnlyMemory<byte>> Read(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        // Every read asks for a whole piece, so a buffer between would only be copied from.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, bufferSize: 0);
        var pieces = ImmutableArray.CreateBuilder<ReadOnlyMemory<byte>>();
        for (var left = file.Length; left > 0; left -= pieces[^1].Length)
        {
            var piece = new byte[Math.Min(left, pieceLength)];
            file.ReadExactly(piece);
            pieces.Add(piece);
        }
        return pieces.ToImmutable();
    }
}
