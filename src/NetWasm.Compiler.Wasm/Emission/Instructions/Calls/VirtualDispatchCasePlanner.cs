// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

// A run of receiver type ids, LowTypeId through HighTypeId, that one target serves.
internal sealed record VirtualDispatchCase(DispatchTargetModel Target, int LowTypeId, int HighTypeId);

internal interface IVirtualDispatchCasePlanner
{
    // The checked targets as cases ordered by type id, given the site's receivers: every receiver it can have when
    // exhaustive (its targets by type); otherwise the receivers the flow found, and an id outside them is a receiver
    // the flow missed, which no run may take.
    ImmutableArray<VirtualDispatchCase> Plan(
        ImmutableArray<DispatchTargetModel> checkedTargets,
        ImmutableArray<DispatchTargetModel> receivers,
        bool exhaustive);
}

// Targets whose code is the same share a case, so a dispatch emits that code once for each run
// of their receivers' type ids that no other receiver of the site interrupts; an id no receiver
// has never reaches the dispatch. A target's code is its method's and, where that code depends on
// it, its receiver's type (DispatchTargetCode). Every enum's IConvertible, Equals, GetHashCode
// and ToString is Enum's, whose intrinsics test the enum type themselves, so one case serves
// them all where one case each made a dispatch's code grow with the square of the enum count.
internal sealed class VirtualDispatchCasePlanner(
    ITypeLayoutProvider typeLayouts,
    IRuntimeIntrinsicRegistry intrinsics) : IVirtualDispatchCasePlanner
{
    private readonly ITypeLayoutProvider _typeLayouts =
        typeLayouts ?? throw new ArgumentNullException(nameof(typeLayouts));
    private readonly IRuntimeIntrinsicRegistry _intrinsics =
        intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public ImmutableArray<VirtualDispatchCase> Plan(
        ImmutableArray<DispatchTargetModel> checkedTargets,
        ImmutableArray<DispatchTargetModel> receivers,
        bool exhaustive)
    {
        var occupied = receivers.Select(TypeId).Distinct().Order().ToArray();
        var cases = new List<VirtualDispatchCase>();
        foreach (var group in checkedTargets.GroupBy(target => DispatchTargetCode.Of(target, _intrinsics)))
        {
            var members = group.Select(target => (Id: TypeId(target), Target: target))
                .DistinctBy(member => member.Id)
                .OrderBy(member => member.Id)
                .ToArray();
            var first = members[0];
            var high = first.Id;
            foreach (var member in members.Skip(1))
            {
                // A run spans ids no receiver has only where the receivers are every one the site can have; otherwise
                // a missed receiver's id must reach the fallback, which throws.
                if (exhaustive ? occupied[Array.BinarySearch(occupied, high) + 1] != member.Id : member.Id != high + 1)
                {
                    cases.Add(new(first.Target, first.Id, high));
                    first = member;
                }
                high = member.Id;
            }
            cases.Add(new(first.Target, first.Id, high));
        }
        return [.. cases.OrderBy(dispatchCase => dispatchCase.LowTypeId)];
    }

    private int TypeId(DispatchTargetModel target) =>
        _typeLayouts.GetObjectLayout(target.ReceiverType).TypeId;
}
