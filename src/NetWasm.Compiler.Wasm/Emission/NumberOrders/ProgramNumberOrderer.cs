// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

internal sealed class ProgramNumberOrderer : IProgramNumberOrderer
{
    public ImmutableArray<OrderedNumber<T>> Order<T>(IEnumerable<T> items, Func<T, ProgramNumber> number)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(number);
        var given = items as T[] ?? [.. items];
        var numbers = new ProgramNumber[given.Length];
        var places = new Place[given.Length];
        for (var index = 0; index < given.Length; index++)
        {
            numbers[index] = number(given[index]);
            places[index] = new((long)numbers[index].Value + numbers[index].Offset, index);
        }
        var ordered = ImmutableArray.CreateBuilder<OrderedNumber<T>>(given.Length);
        long? before = null;
        foreach (var (value, index) in Sorted(places))
        {
            var step = value == before ? NumberStep.Same : value == before + 1 ? NumberStep.Next : NumberStep.Apart;
            ordered.Add(new(given[index], step) { Number = numbers[index] });
            before = value;
        }
        return ordered.MoveToImmutable();
    }

    // A stable merge sort of the stretches already in order. A type test of thousands of types, which many methods
    // share, gives them in one or two stretches, so ordering them is a pass or two.
    private static Place[] Sorted(Place[] places)
    {
        var starts = new List<int> { 0 };
        for (var index = 1; index < places.Length; index++)
        {
            if (places[index].Value < places[index - 1].Value) starts.Add(index);
        }
        var (from, to) = (places, starts.Count > 1 ? new Place[places.Length] : places);
        while (starts.Count > 1)
        {
            var merged = new List<int>((starts.Count + 1) / 2);
            for (var run = 0; run < starts.Count; run += 2)
            {
                var second = run + 1 < starts.Count ? starts[run + 1] : from.Length;
                var end = run + 2 < starts.Count ? starts[run + 2] : from.Length;
                Merge(from.AsSpan(starts[run]..second), from.AsSpan(second..end), to.AsSpan(starts[run]..end));
                merged.Add(starts[run]);
            }
            (from, to, starts) = (to, from, merged);
        }
        return from;
    }

    private static void Merge(ReadOnlySpan<Place> first, ReadOnlySpan<Place> second, Span<Place> to)
    {
        var (left, right) = (0, 0);
        for (var place = 0; place < to.Length; place++)
        {
            to[place] = right == second.Length || left < first.Length && first[left].Value <= second[right].Value
                ? first[left++]
                : second[right++];
        }
    }

    private readonly record struct Place(long Value, int Index);
}
