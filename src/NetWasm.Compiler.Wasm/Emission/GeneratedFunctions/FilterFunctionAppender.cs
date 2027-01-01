// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class FilterFunctionAppender(
    IFilterSequenceEmitterFactory sequenceEmitters,
    IFilterFuncletEmitter filters,
    IFilterEmissionCountMerger emissionCounts) : IFilterFunctionAppender
{
    internal const string NamePrefix = "filter.";

    public void Append(
        IList<WasmFunctionDefinition> functions,
        int importCount,
        IDictionary<int, int> indices,
        FilterFunclet filter,
        FilterEnvironmentLayout environment,
        InstructionModuleTarget target,
        IFunctionIndexResolver functionIndices,
        IList<ManagedMethodEmissionRecord> managedMethodEmissions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(importCount);
        ArgumentNullException.ThrowIfNull(indices);
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(functionIndices);
        ArgumentNullException.ThrowIfNull(managedMethodEmissions);

        indices.Add(filter.Id, importCount + functions.Count);
        var sequence = sequenceEmitters.Create(target, functionIndices);
        // The funclet publishes into its method's root frame, so by the slots the method's own safepoints use.
        var rootMap = environment.ParentRootMap ?? target.RootMaps.Required(ManagedMethodBodyKey.Resolve(filter.Method));
        var emission = filters.Emit(
            filter,
            environment,
            rootMap,
            sequence,
            target.MethodPlans.MemberExecution,
            target.FunctionIndices.ManagedThrowFunctionIndex);
        functions.Add(new WasmFunctionDefinition(
            NamePrefix + filter.Id.ToString(CultureInfo.InvariantCulture),
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.ManagedAddress),
            emission.Body));
        emissionCounts.Merge(
            managedMethodEmissions,
            filter.Method,
            emission.OriginalBlockEmissionCounts);
    }
}
