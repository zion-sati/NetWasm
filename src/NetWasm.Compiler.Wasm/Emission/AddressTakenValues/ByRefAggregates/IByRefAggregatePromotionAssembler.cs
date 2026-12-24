// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

internal interface IByRefAggregatePromotionAssembler
{
    // The plan of the candidates a scan left: those no address of escaped and whose lanes pay for themselves.
    ManagedByRefAggregatePromotionPlan Assemble(StructuredMethod method, ByRefOriginScan scan);
}
