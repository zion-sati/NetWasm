// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IFinalizerDispatcherEmitter
{
    byte[] Emit(
        FinalizerDispatchPlan[] finalizableTypes,
        RuntimeImportSelection runtimeImports,
        IFunctionIndexResolver functionIndices);
}

internal sealed record FinalizerDispatchPlan(
    int TypeId,
    MethodInstanceModel Finalizer);
