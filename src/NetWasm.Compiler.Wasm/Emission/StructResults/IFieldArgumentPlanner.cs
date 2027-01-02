// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

internal interface IFieldArgumentPlanner
{
    // laneLocals: the value locals kept in lanes or promoted, whose stores do not write a frame copy. ownedStores: the stores another plan emits.
    FieldArgumentPlan Plan(StructuredMethod method, MethodDefinitionModel definition, MethodSignatureModel signature,
        StructResultShape? returnShape, IReadOnlySet<int> laneLocals, IReadOnlySet<int> ownedStores);
}
