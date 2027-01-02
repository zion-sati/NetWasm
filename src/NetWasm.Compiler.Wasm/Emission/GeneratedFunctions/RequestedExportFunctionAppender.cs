// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class RequestedExportFunctionAppender(
    IOutwardMethodFunctionAppender outwardMethods,
    IEmptyFunctionClassifier emptyFunctions,
    IMethodInitializationTriggerClassifier initializationTriggers) :
    IRequestedExportFunctionAppender
{
    public void Append(
        IList<WasmFunctionDefinition> functions,
        int importCount,
        IDictionary<string, int> requestedExportIndices,
        IDictionary<string, int> asyncHelperIndices,
        string exportName,
        MethodInstanceModel method,
        IReadOnlyDictionary<EntityKey, JavaScriptAsyncMethodBinding> asyncBindings,
        RuntimeInitializationPlan initialization,
        bool hasFinalizers,
        WasmModuleProfile profile,
        IFunctionIndexResolver functionIndices,
        InteropImportPlan interopImports,
        ICollection<ManagedBoundaryPlanEntry> boundaryEntries)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(importCount);
        ArgumentNullException.ThrowIfNull(requestedExportIndices);
        ArgumentNullException.ThrowIfNull(asyncHelperIndices);
        ArgumentException.ThrowIfNullOrWhiteSpace(exportName);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(asyncBindings);
        ArgumentNullException.ThrowIfNull(initialization);
        ArgumentNullException.ThrowIfNull(functionIndices);
        ArgumentNullException.ThrowIfNull(interopImports);
        ArgumentNullException.ThrowIfNull(boundaryEntries);

        var selectedDefinition = method.Definition with
        {
            Signature = method.Signature,
        };
        asyncBindings.TryGetValue(method.Definition.Key, out var asyncBinding);
        var requestedExportIndex = outwardMethods.Append(new(
            functions,
            importCount,
            asyncHelperIndices,
            $"netwasm.export.{exportName}",
            exportName,
            selectedDefinition,
            asyncBinding,
            asyncBinding is null
                ? null
                : ManagedAsyncBoundaryNames.ForExport(asyncBinding, exportName),
            asyncBinding is null
                ? null
                : ManagedAsyncBoundaryKinds.Export with
                {
                    Start = interopImports.UseJavaScriptExportBoundary ||
                        profile == WasmModuleProfile.CoreApplication
                        ? ManagedBoundaryKind.AsynchronousExportStart
                        : ManagedBoundaryKind.ComponentAdapter,
                },
            initialization,
            hasFinalizers,
            interopImports.UseJavaScriptExportBoundary ||
                profile == WasmModuleProfile.CoreApplication,
            interopImports.UseJavaScriptExportBoundary ||
                profile == WasmModuleProfile.CoreApplication
                ? ManagedBoundaryKind.SynchronousExport
                : ManagedBoundaryKind.ComponentAdapter,
            functionIndices,
            boundaryEntries,
            InteropImports: interopImports,
            // A module initializer and a class's own static constructor run before a method that does nothing too.
            MethodDoesNothing: initialization.EntryTests is not null && initialization.ModuleInitializers.IsEmpty &&
                !initializationTriggers.Classify(method.Definition) &&
                emptyFunctions.IsEmpty(functions[functionIndices.Resolve(method.Definition.Key) - importCount])));
        requestedExportIndices.Add(exportName, requestedExportIndex);
    }
}
