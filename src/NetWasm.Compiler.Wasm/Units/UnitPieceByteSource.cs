// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Units;

// Bytes in pieces, where a value may be in more than one of them. Only such a value is copied.
internal sealed class UnitPieceByteSource(ImmutableArray<ReadOnlyMemory<byte>> pieces) : IUnitByteSource
{
    private long _remaining = pieces.Sum(static piece => (long)piece.Length);
    private ReadOnlyMemory<byte> _piece;
    private int _next;

    public ReadOnlyMemory<byte> Extend(ReadOnlyMemory<byte> left, int count)
    {
        if (count - left.Length > _remaining) return left;
        if (left.IsEmpty)
        {
            Open();
            if (_piece.Length >= count) return Take(_piece.Length);
        }
        var value = new byte[count];
        left.CopyTo(value);
        for (var at = left.Length; at < count;)
        {
            Open();
            var part = Take(Math.Min(_piece.Length, count - at));
            part.CopyTo(value.AsMemory(at));
            at += part.Length;
        }
        return value;
    }

    // The next piece, where the last was taken whole.
    private void Open()
    {
        while (_piece.IsEmpty && _next < pieces.Length) _piece = pieces[_next++];
    }

    private ReadOnlyMemory<byte> Take(int count)
    {
        var part = _piece[..count];
        _piece = _piece[count..];
        _remaining -= count;
        return part;
    }
}
