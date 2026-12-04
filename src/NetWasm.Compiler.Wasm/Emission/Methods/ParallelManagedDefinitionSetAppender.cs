// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class ParallelManagedDefinitionSetAppender(
    IManagedBodyBatchEmitterFactory batches,
    ICompiledUnitPreparer preparer,
    ICompiledUnitCapturer units) : IManagedDefinitionSetAppender
{
    public void Append(IList<WasmFunctionDefinition> functions,
        IDictionary<string, FilterEnvironmentLayout> filterEnvironments,
        ICollection<ManagedMethodEmissionRecord> emissions,
        ImmutableArray<ManagedDefinitionEmission> orderedMethods,
        IReadOnlyDictionary<EntityKey, StructuredMethod> methods,
        IReadOnlyDictionary<EntityKey, MethodRootMap> rootMaps,
        InstructionModuleTarget target, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(filterEnvironments);
        ArgumentNullException.ThrowIfNull(emissions);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(rootMaps);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(functionIndices);
        if (orderedMethods.IsEmpty) return;

        using var batch = batches.Create();
        batch.Emit(orderedMethods, methods, rootMaps, target, functionIndices, (index, result) =>
        {
            var method = orderedMethods[index];
            units.Capture(method.Identity.CanonicalName, result,
                methods[method.MethodKey], rootMaps[method.MethodKey]);
            functions.Add(result.Function);
            filterEnvironments[result.EnvironmentKey] = result.Environment;
            emissions.Add(result.Record);
        }, (start, results) => preparer.Prepare(
            [.. results.Select((result, offset) => (orderedMethods[start + offset].Identity.CanonicalName, result))]));
    }
}
