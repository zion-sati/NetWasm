// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

internal sealed class AddressTakenAggregatePromotionPlanner(
    IAggregateLocalFinder locals,
    IBlockOriginTracker origins,
    IAggregatePromotionAssembler assembler) : IAddressTakenAggregatePromotionPlanner
{
    private readonly IAggregateLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IBlockOriginTracker _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IAggregatePromotionAssembler _assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));

    public AddressTakenAggregatePromotionPlan Plan(AddressTakenPromotionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Method);
        ArgumentNullException.ThrowIfNull(request.CallSites);
        ArgumentNullException.ThrowIfNull(request.ByRefEffects);

        var method = request.Method;
        if (!request.Enabled || !method.ExceptionGroups.IsEmpty)
        {
            return AddressTakenAggregatePromotionPlan.Empty;
        }

        var candidates = _locals.Find(method);
        if (candidates.Count == 0)
        {
            return AddressTakenAggregatePromotionPlan.Empty;
        }

        var scan = new AddressOriginScan(candidates.ToDictionary(pair => pair.Key, pair => pair.Value.Type));
        foreach (var block in method.Blocks.Values.OrderBy(block => block.StartOffset))
        {
            _origins.Track(scan, request, block);
        }
        return _assembler.Assemble(method, candidates, scan);
    }
}
