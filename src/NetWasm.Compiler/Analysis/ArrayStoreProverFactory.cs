// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal static class ArrayStoreProverFactory
{
    // The prover under the settings that make emission leave out the checks of exact stores.
    public static ArrayStoreProver Create(
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields,
        WasmOptimizationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(new ExactArrayStoreAnalysisFactory().Create(typeDefinitions, fields),
            settings.ArrayStoreCheckElimination == ArrayStoreCheckEliminationPolicy.ExactElementTypes);
    }
}
