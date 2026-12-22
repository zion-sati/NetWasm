// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IStructLanePlanner
{
    // promotedLocals: the locals the aggregate value plan keeps in lanes of its own; projectedStores: the stores an
    // aggregate promotion's projection or a scalar-replaced aggregate's access emits.
    StructLanePlan Plan(StructuredMethod method, MethodRootMap roots, StructResultShape? returnShape, IReadOnlySet<int> promotedLocals,
        IReadOnlySet<int> projectedStores);
}
