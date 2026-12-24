// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal interface IAggregatePromotionAssembler
{
    // The plan of the candidates a scan left: those no address of escaped and whose lanes pay for themselves.
    AddressTakenAggregatePromotionPlan Assemble(
        StructuredMethod method,
        IReadOnlyDictionary<int, AddressTakenAggregateLocalPlan> candidates,
        AddressOriginScan scan);
}
