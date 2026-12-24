// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;

internal sealed class PromotionPlanAssembler : IPromotionPlanAssembler
{
    public AddressTakenScalarPromotionPlan Assemble(AddressOriginScan scan)
    {
        foreach (var local in scan.Rejected)
        {
            scan.Promoted.Remove(local);
        }
        if (scan.Promoted.Count == 0)
        {
            return AddressTakenScalarPromotionPlan.Empty;
        }

        var calls = scan.Synchronizations
            .Select(pair => new
            {
                pair.Key,
                Locals = pair.Value.Locals
                    .Where(scan.Promoted.ContainsKey)
                    .Order()
                    .ToImmutableArray(),
                Reloads = pair.Value.Reloads
                    .Where(scan.Promoted.ContainsKey)
                    .Order()
                    .ToImmutableArray(),
            })
            .Where(call => !call.Locals.IsEmpty)
            .ToImmutableDictionary(
                call => call.Key,
                call => new AddressTakenScalarCallSynchronization(
                    call.Locals,
                    call.Reloads));

        return new(
            scan.Promoted.OrderBy(pair => pair.Key).ToImmutableDictionary(),
            calls);
    }
}
