// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

// Moves what was written into pieces, so no array holds all of a large program's plans, and refuses plans past the policy's size.
internal sealed class UnitPlanRoom(IUnitPlanSizePolicy sizes) : IUnitWriterRoom
{
    internal const int PieceLength = 1 << 20;

    private readonly IUnitPlanSizePolicy _sizes = sizes ?? throw new ArgumentNullException(nameof(sizes));
    private readonly List<ReadOnlyMemory<byte>> _pieces = [];
    private long _length;

    // What was taken so far, in order.
    internal IReadOnlyList<ReadOnlyMemory<byte>> Pieces => _pieces;

    public void Make(ArrayBufferWriter<byte> written)
    {
        ArgumentNullException.ThrowIfNull(written);
        if (written.WrittenCount == 0) return;
        _length += written.WrittenCount;
        if (!_sizes.Allows(_length)) throw new UnitPlansTooLargeException(_length);
        _pieces.Add(written.WrittenSpan.ToArray());
        written.ResetWrittenCount();
    }
}
