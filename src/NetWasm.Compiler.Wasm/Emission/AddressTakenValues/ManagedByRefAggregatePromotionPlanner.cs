// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

internal sealed class ManagedByRefAggregatePromotionPlanner(
    IByRefAggregateParameterFinder parameters,
    IByRefBlockOriginTracker origins,
    IByRefAggregatePromotionAssembler assembler) : IManagedByRefAggregatePromotionPlanner
{
    private readonly IByRefAggregateParameterFinder _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    private readonly IByRefBlockOriginTracker _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IByRefAggregatePromotionAssembler _assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));

    public ManagedByRefAggregatePromotionPlan Plan(ManagedByRefAggregatePromotionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Method);
        ArgumentNullException.ThrowIfNull(request.CallSites);

        var method = request.Method;
        if (!request.Enabled || !method.ExceptionGroups.IsEmpty)
        {
            return ManagedByRefAggregatePromotionPlan.Empty;
        }

        var candidates = _parameters.Find(method.Header);
        if (candidates.Count != 1)
        {
            return ManagedByRefAggregatePromotionPlan.Empty;
        }

        var scan = new ByRefOriginScan(candidates);
        foreach (var block in method.Blocks.Values.OrderBy(block => block.StartOffset))
        {
            _origins.Track(scan, request, block);
        }
        return _assembler.Assemble(method, scan);
    }
}
