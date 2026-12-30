// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

// A method's exception regions as offset ranges, sorted once: every protected block and handler as (start, length), and
// every filter as (start, start of its handler).
internal sealed class ExceptionRegionRanges
{
    private readonly (int Start, int Length)[] _tries;
    private readonly (int Start, int Length)[] _handlers;
    private readonly (int Start, int Handler)[] _filters;

    internal ExceptionRegionRanges(ImmutableArray<CilExceptionRegion> regions)
    {
        _tries = [.. regions.Select(static region => (region.TryOffset, region.TryLength)).Order()];
        _handlers = [.. regions.Select(static region => (region.HandlerOffset, region.HandlerLength)).Order()];
        _filters = [.. regions.Where(static region => region.FilterOffset is not null)
            .Select(static region => (region.FilterOffset!.Value, region.HandlerOffset)).Order()];
    }

    // Whether the range is a whole protected block or handler inside which no other region starts: its only edges out
    // are its leaves, and no transfer inside it crosses a region's boundary. Each sorted list is searched for the
    // range's start and read only while it returns that range itself, so the answer costs a binary search plus the
    // regions that share the range: a scan of every region for each range made N protected blocks cost N squared.
    internal bool HoldsNoOtherRegion(int offset, int length)
    {
        var end = offset + length;
        var whole = false;
        if (!OnlyThisRange(_tries, offset, length, ref whole) || !OnlyThisRange(_handlers, offset, length, ref whole))
        {
            return false;
        }
        var filter = FirstFrom(_filters, offset);
        return (filter == _filters.Length || _filters[filter].Start >= end) && whole;
    }

    // The handler that an exception reaches at the offset, from its start to its end: the one that starts there, or the
    // one behind the filter that does; neither starts there, no answer.
    internal (int Start, int End)? HandlerEnteredAt(int offset)
    {
        var filter = FirstFrom(_filters, offset);
        var start = filter < _filters.Length && _filters[filter].Start == offset ? _filters[filter].Handler : offset;
        var index = FirstFrom(_handlers, start);
        return index < _handlers.Length && _handlers[index].Start == start ? (start, start + _handlers[index].Length) : null;
    }

    // Whether every range of the sorted list that starts inside [offset, offset + length) is that range, noting in
    // whole whether one is.
    private static bool OnlyThisRange((int Start, int Length)[] ranges, int offset, int length, ref bool whole)
    {
        for (var index = FirstFrom(ranges, offset);
             index < ranges.Length && (ranges[index].Start == offset || ranges[index].Start < offset + length);
             index++)
        {
            if (ranges[index] == (offset, length))
            {
                whole = true;
            }
            else if (ranges[index].Start < offset + length)
            {
                return false;
            }
        }
        return true;
    }

    // The index of the first range that starts at or after the offset.
    private static int FirstFrom((int Start, int Length)[] ranges, int offset)
    {
        var low = 0;
        var high = ranges.Length;
        while (low < high)
        {
            var middle = low + ((high - low) >> 1);
            if (ranges[middle].Start < offset) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}
