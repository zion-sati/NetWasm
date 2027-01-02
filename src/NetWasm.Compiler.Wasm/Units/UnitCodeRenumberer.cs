// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Gives a unit's code this compile's numbers: a number in the code came from one of the method's answers, and is what that
/// answer gives in its place now.
/// </summary>
internal sealed class UnitCodeRenumberer(IProgramNumberOrderer orderer) : IUnitCodeRenumberer
{
    private readonly IProgramNumberOrderer _orderer = orderer ?? throw new ArgumentNullException(nameof(orderer));

    public UnitRenumbering Renumber(UnitSegment segment, UnitRecord unit)
    {
        ArgumentNullException.ThrowIfNull(segment);
        var written = unit.Numbers;
        if (written.IsEmpty) return UnitRenumbering.Of(written);
        // What the code takes is looked for in the answers, not the other way round: some answers hold many numbers.
        var now = new Dictionary<ProgramNumber, int?>();
        foreach (var place in written.Places)
        {
            now[Key(place.Constant.Number)] = null;
            if (place.Constant.From is { } from) now[Key(from)] = null;
        }
        foreach (var number in written.Orders.SelectMany(static order => order)) now[Key(number)] = null;
        for (var index = 0; index < unit.QueryCount; index++)
        {
            var range = segment.NumbersOf(unit.QueryId(index));
            for (var number = range.Start; number < range.Start + range.Count; number++)
            {
                var key = segment.Number(number).Number;
                if (!now.TryGetValue(key, out var known)) continue;
                var value = segment.Numbers.Now(number);
                if (known is { } other && other != value) return UnitRenumbering.Failed(UnitRenumberingFailure.Split);
                now[key] = value;
            }
        }
        if (now.ContainsValue(null)) return UnitRenumbering.Failed(UnitRenumberingFailure.Unanswered);
        ProgramNumber Now(ProgramNumber number) => new ProgramNumber(number.Kind, now[Key(number)]!.Value).Plus(number.Offset);
        var orders = ImmutableArray.CreateBuilder<ImmutableArray<ProgramNumber>>(written.Orders.Length);
        foreach (var order in written.Orders)
        {
            ImmutableArray<ProgramNumber> moved = [.. order.Select(Now)];
            if (!Steps(order).SequenceEqual(Steps(moved))) return UnitRenumbering.Failed(UnitRenumberingFailure.Reordered);
            orders.Add(moved);
        }
        return UnitRenumbering.Of(new(
            [.. written.Places.Select(place => place with
            {
                Constant = place.Constant with
                {
                    Number = Now(place.Constant.Number),
                    From = place.Constant.From is { } from ? Now(from) : null,
                },
            })],
            orders.MoveToImmutable()));
    }

    // The places of an order's numbers once ordered, and how each compares with the one before.
    private IEnumerable<(int Place, NumberStep Step)> Steps(ImmutableArray<ProgramNumber> order) =>
        _orderer.Order(Enumerable.Range(0, order.Length), place => order[place]).Select(static entry => (entry.Item, entry.Step));

    private static ProgramNumber Key(ProgramNumber number) => new(number.Kind, number.Value);
}
