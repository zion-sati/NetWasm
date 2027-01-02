// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

// A run of receiver type ids, LowTypeId through HighTypeId, that one target serves.
internal sealed record VirtualDispatchCase(DispatchTargetModel Target, ProgramNumber LowTypeId, ProgramNumber HighTypeId);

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
    IRuntimeIntrinsicRegistry intrinsics,
    IProgramNumberOrderer numbers) : IVirtualDispatchCasePlanner
{
    private readonly ITypeLayoutProvider _typeLayouts =
        typeLayouts ?? throw new ArgumentNullException(nameof(typeLayouts));
    private readonly IRuntimeIntrinsicRegistry _intrinsics =
        intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IProgramNumberOrderer _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));

    public ImmutableArray<VirtualDispatchCase> Plan(
        ImmutableArray<DispatchTargetModel> checkedTargets,
        ImmutableArray<DispatchTargetModel> receivers,
        bool exhaustive)
    {
        // A receiver that no checked target serves has no group here, and ends the runs it is between.
        var groups = checkedTargets.GroupBy(target => DispatchTargetCode.Of(target, _intrinsics))
            .SelectMany(static (group, index) => group.Select(target => (Target: target, Group: index)));
        var cases = new List<VirtualDispatchCase>();
        var open = new Dictionary<int, (int Case, int Receiver)>();
        var receiver = 0;
        var step = NumberStep.Apart;
        foreach (var ordered in _numbers.Order(
            receivers.Select(static target => (Target: target, Group: -1)).Concat(groups), item => TypeId(item.Target)))
        {
            var (item, id) = (ordered.Item, ordered.Number);
            if (ordered.Step != NumberStep.Same)
            {
                receiver++;
                step = ordered.Step;
            }
            if (item.Group < 0) continue;
            // A run spans ids no receiver has only where the receivers are every one the site can have; otherwise a
            // missed receiver's id must reach the fallback, which throws.
            if (open.TryGetValue(item.Group, out var run) &&
                (run.Receiver == receiver || run.Receiver == receiver - 1 && (exhaustive || step == NumberStep.Next)))
            {
                cases[run.Case] = cases[run.Case] with { HighTypeId = id };
            }
            else
            {
                run.Case = cases.Count;
                cases.Add(new(item.Target, id, id));
            }
            open[item.Group] = (run.Case, receiver);
        }
        return [.. cases];
    }

    private ProgramNumber TypeId(DispatchTargetModel target) =>
        _typeLayouts.GetObjectLayout(target.ReceiverType).TypeId;
}
