// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

internal static class AddressTakenScalarPromotionPlannerFactory
{
    public static AddressTakenScalarPromotionPlanner Create() =>
        new(
            new PromotableLocalFinder(),
            new BlockOriginTracker(
                new DirectCallEffectApplier(),
                new UnprojectedFieldOriginApplier(),
                new UnmodeledInstructionApplier(new ProducedValueCounter())),
            new PromotionPlanAssembler());
}
