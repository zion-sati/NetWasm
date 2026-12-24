// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using System;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

internal sealed class AddressTakenScalarPromotionPlanner(
    IPromotableLocalFinder promotableLocals,
    IBlockOriginTracker origins,
    IPromotionPlanAssembler assembler) :
    IAddressTakenScalarPromotionPlanner
{
    private readonly IPromotableLocalFinder _promotableLocals = promotableLocals ?? throw new ArgumentNullException(nameof(promotableLocals));
    private readonly IBlockOriginTracker _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IPromotionPlanAssembler _assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));

    public AddressTakenScalarPromotionPlan Plan(
        AddressTakenPromotionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Method);
        ArgumentNullException.ThrowIfNull(request.CallSites);
        ArgumentNullException.ThrowIfNull(request.ByRefEffects);

        var method = request.Method;
        if (!request.Enabled || !method.ExceptionGroups.IsEmpty)
        {
            return AddressTakenScalarPromotionPlan.Empty;
        }

        var promoted = _promotableLocals.Find(method);
        if (promoted.Count == 0)
        {
            return AddressTakenScalarPromotionPlan.Empty;
        }

        var scan = new AddressOriginScan(promoted);
        foreach (var block in method.Blocks.Values.OrderBy(block => block.StartOffset))
        {
            _origins.Track(scan, request, block);
        }
        return _assembler.Assemble(scan);
    }
}
