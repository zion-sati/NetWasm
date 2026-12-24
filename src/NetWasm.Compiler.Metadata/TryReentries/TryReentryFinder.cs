// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class TryReentryFinder(IExceptionZoneNestingBuilder nestings, IEnteredZoneFinder enteredZones) : ITryReentryFinder
{
    private readonly IExceptionZoneNestingBuilder _nestings = nestings ?? throw new ArgumentNullException(nameof(nestings));
    private readonly IEnteredZoneFinder _enteredZones = enteredZones ?? throw new ArgumentNullException(nameof(enteredZones));

    public IReadOnlyDictionary<int, TryReentry> Find(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CilExceptionRegion> regions)
    {
        var nesting = _nestings.Build(instructions, regions);
        var regionsByTry = RegionsByTry(regions);
        var reentries = new Dictionary<int, TryReentry>();
        foreach (var instruction in instructions)
        {
            if (instruction is not { Operation: CilOperation.Leave, Operand: CilOperand.BranchTarget { Offset: var target } })
            {
                continue;
            }
            var entered = _enteredZones.Find(regions, nesting, instruction.Offset, target);
            if (Reentered(regions, regionsByTry, entered, instruction.Offset, target) is { } zone)
            {
                reentries[instruction.Offset] = new(zone, target);
            }
        }
        return reentries;
    }

    // The regions of each try, in order: a leave can re-enter only a try it enters.
    private static Dictionary<ExceptionZone, List<int>> RegionsByTry(ImmutableArray<CilExceptionRegion> regions)
    {
        var regionsByTry = new Dictionary<ExceptionZone, List<int>>();
        for (var index = 0; index < regions.Length; index++)
        {
            var zone = ExceptionZone.TryOf(regions[index]);
            if (!regionsByTry.TryGetValue(zone, out var list)) regionsByTry[zone] = list = [];
            list.Add(index);
        }
        return regionsByTry;
    }

    // The try of the first region whose handler the leave is in, when the leave enters nothing but that try and tries
    // nested in it that start at the target.
    private static ExceptionZone? Reentered(
        ImmutableArray<CilExceptionRegion> regions,
        Dictionary<ExceptionZone, List<int>> regionsByTry,
        IReadOnlyList<ExceptionZone> entered,
        int offset,
        int target)
    {
        var candidates = new List<int>();
        foreach (var zone in entered)
        {
            if (regionsByTry.TryGetValue(zone, out var list)) candidates.AddRange(list);
        }
        candidates.Sort();
        foreach (var index in candidates)
        {
            var region = regions[index];
            var own = ExceptionZone.TryOf(region);
            if (region.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter &&
                ExceptionZone.HandlerOf(region).Holds(offset) &&
                entered.All(zone => zone == own ||
                    zone.Kind == ExceptionZoneKind.Try && zone.Start == target && own.Covers(zone.Range)))
            {
                return own;
            }
        }
        return null;
    }
}
