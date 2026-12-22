// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;

internal interface IPromotionPlanAssembler
{
    // The plan for the locals no address escaped from, with the calls that synchronize them.
    AddressTakenScalarPromotionPlan Assemble(AddressOriginScan scan);
}
