// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Threading;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The values of the program's numbers in a segment's answers, by their place in it: as the segment was written, as the last
/// compile had them, and as this compile gives them. A segment never changes, so a compile that moves some keeps the values of
/// all of the segment's in the manifest.
/// </summary>
internal sealed class UnitSegmentNumbers(UnitSegment segment, int count, ReadOnlyMemory<byte> last)
{
    private readonly Lock _gate = new();
    private int[]? _now;

    // Whether this compile gave some another value than the last one, so the manifest must be written again.
    internal bool HasGiven => Volatile.Read(ref _now) is not null;

    // Whether some have another value than the segment holds, now or since an earlier compile.
    internal bool HasMoved => !last.IsEmpty || HasGiven;

    // This compile's value of a number; the last one's where it gave none.
    internal int Now(int index) => Volatile.Read(ref _now) is { } now ? now[index] : Last(index);

    // This compile's values of an answer's numbers. A query is answered before the units that ask it take them.
    internal void Give(UnitNumberRange range, ReadOnlySpan<ProgramNumber> numbers)
    {
        var moved = false;
        for (var index = 0; index < range.Count; index++) moved |= numbers[index].Value != Last(range.Start + index);
        if (!moved) return;
        var now = Values();
        for (var index = 0; index < range.Count; index++) now[range.Start + index] = numbers[index].Value;
    }

    // This compile's values, for the next one; none where they are what the segment holds.
    internal byte[] Kept()
    {
        for (var index = 0; index < count; index++)
        {
            if (Now(index) == segment.Number(index).Number.Value) continue;
            var kept = new byte[count * UnitStoreFormat.NumberValueSize];
            for (var number = 0; number < count; number++) BinaryPrimitives.WriteInt32LittleEndian(kept.AsSpan(number * UnitStoreFormat.NumberValueSize), Now(number));
            return kept;
        }
        return [];
    }

    private int Last(int index) => last.IsEmpty
        ? segment.Number(index).Number.Value
        : BinaryPrimitives.ReadInt32LittleEndian(last.Span[(index * UnitStoreFormat.NumberValueSize)..]);

    private int[] Values()
    {
        lock (_gate)
        {
            if (_now is { } known) return known;
            var now = new int[count];
            for (var index = 0; index < now.Length; index++) now[index] = Last(index);
            Volatile.Write(ref _now, now);
            return now;
        }
    }
}
