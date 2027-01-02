// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal sealed class TypeRunFinder(IProgramNumberOrderer numbers) : ITypeRunFinder
{
    private readonly IProgramNumberOrderer _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));

    public TypeTestRuns Find(TypeTestNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(numbers);
        var ids = numbers.Ids;
        var ordered = _numbers.Order(Enumerable.Range(0, ids.Length), index => ids[index]);
        var (distinct, places) = Placed(ordered);
        var matching = places.AsSpan(0, numbers.Matches);
        // Without a last subtype, whose number is then none, the interval is empty.
        var interval = numbers.HasInterval ? (First: places[numbers.Matches], Last: places[numbers.Matches + 1]) : (First: 1, Last: 0);
        if (matching.IndexOfAnyInRange(interval.First, interval.Last) < 0) interval = (First: 1, Last: 0);
        return new(Runs(ids, distinct, matching, interval),
            [.. Enumerable.Range(numbers.Shared, ids.Length - numbers.Shared)
                .Where(index => places[index] < interval.First || places[index] > interval.Last).Select(index => ids[index])]);
    }

    // The different ids in order, and each given id's place among them.
    private static (List<OrderedNumber<int>> Distinct, int[] Places) Placed(ImmutableArray<OrderedNumber<int>> ordered)
    {
        var distinct = new List<OrderedNumber<int>>(ordered.Length);
        var places = new int[ordered.Length];
        foreach (var number in ordered)
        {
            if (number.Step != NumberStep.Same) distinct.Add(number);
            places[number.Item] = distinct.Count - 1;
        }
        return (distinct, places);
    }

    private static ImmutableArray<TypeRun> Runs(
        ImmutableArray<ProgramNumber> ids, List<OrderedNumber<int>> distinct, ReadOnlySpan<int> matching, (int First, int Last) interval)
    {
        var included = new bool[distinct.Count];
        foreach (var place in matching) included[place] = true;
        for (var place = interval.First; place <= interval.Last; place++) included[place] = true;
        var runs = ImmutableArray.CreateBuilder<TypeRun>();
        for (var place = 0; place < included.Length; place++)
        {
            if (!included[place]) continue;
            var id = ids[distinct[place].Item];
            var continues = place != 0 && included[place - 1] &&
                (distinct[place].Step == NumberStep.Next || place > interval.First && place <= interval.Last);
            if (continues) runs[^1] = new(runs[^1].First, id, IsOneType: false);
            else runs.Add(new(id, id, IsOneType: true));
        }
        return runs.ToImmutable();
    }
}
