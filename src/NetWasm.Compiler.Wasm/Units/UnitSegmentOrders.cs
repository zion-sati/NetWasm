// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The orders of a segment's units, each written once: every method that calls a delegate or an interface of many targets
/// orders the same thousands of numbers.
/// </summary>
internal sealed class UnitSegmentOrders(UnitChunkedBuffer<byte> blob)
{
    private readonly UnitChunkedBuffer<byte> _blob = blob ?? throw new ArgumentNullException(nameof(blob));
    private readonly Dictionary<ImmutableArray<ProgramNumber>, long> _held = new(UnitOrderComparer.Instance);

    // The most bytes the orders the segment does not hold yet can take.
    internal long Room(ImmutableArray<ImmutableArray<ProgramNumber>> orders)
    {
        var room = 0L;
        foreach (var order in orders)
        {
            if (!_held.ContainsKey(order)) room += UnitOrderCodec.MaximumLength(order.Length);
        }
        return room;
    }

    // Where the segment holds the order, which it writes the first time.
    internal long Place(ImmutableArray<ProgramNumber> order)
    {
        if (_held.TryGetValue(order, out var reference)) return reference;
        var bytes = new ArrayBufferWriter<byte>();
        UnitOrderCodec.Write(bytes, order);
        reference = UnitStoreFormat.Pack((int)_blob.WrittenCount, bytes.WrittenCount);
        _blob.Write(bytes.WrittenSpan);
        _held.Add(order, reference);
        return reference;
    }
}
