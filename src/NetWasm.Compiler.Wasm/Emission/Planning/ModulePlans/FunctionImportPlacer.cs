// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal sealed class FunctionImportPlacer(
    INativeImportPlanner nativeImports,
    INativeCallbackPlanBuilder callbacks,
    INativeCallSitePlanner callSites) : IFunctionImportPlacer
{
    private readonly INativeImportPlanner _nativeImports = nativeImports ?? throw new ArgumentNullException(nameof(nativeImports));
    private readonly INativeCallbackPlanBuilder _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
    private readonly INativeCallSitePlanner _callSites = callSites ?? throw new ArgumentNullException(nameof(callSites));

    public FunctionImportPlan Place(WasmEmissionRequest request, int firstIndex)
    {
        ArgumentNullException.ThrowIfNull(request);
        // Methods that declare one WIT function share its import.
        var witIdentities = request.WitImportMethods
            .Select(static method => method.WitImport!.Identity)
            .Distinct()
            .ToImmutableArray();
        var firstWit = firstIndex + request.JSImportMethods.Length;
        var firstNative = firstWit + witIdentities.Length;
        var native = _nativeImports.Plan(request.MethodInstances.Values);
        var firstCallbackGetter = firstNative + native.Imports.Length;
        var callbackPlan = request.NativeCallbacks.Count == 0
            ? NativeCallbackPlan.Empty
            : _callbacks.Build(request.NativeCallbacks, request.AddressedNativeCallbacks, firstCallbackGetter);
        var firstTrampoline = firstCallbackGetter + callbackPlan.AddressedMethods.Length;
        native = native with { CallSites = _callSites.Plan(UnmanagedCallSites(request), callbackPlan, firstTrampoline) };
        var witIndices = witIdentities
            .Select((identity, index) => (Identity: identity, Index: new WasmFunctionIndex(firstWit + index)))
            .ToImmutableDictionary(static item => item.Identity, static item => item.Index);
        var methods = request.JSImportMethods
            .Select((method, index) => (method.Key, Index: new WasmFunctionIndex(firstIndex + index)))
            .Concat(request.WitImportMethods.Select(method => (method.Key, Index: witIndices[method.WitImport!.Identity])))
            .Concat(native.Methods.Select(import => (
                import.Method.Definition.Key,
                Index: new WasmFunctionIndex(firstNative + native.ImportPositions[import.Method.Definition.Key]))))
            .ToImmutableDictionary(static item => item.Key, static item => item.Index);
        return new(native, callbackPlan, methods, firstTrampoline + native.CallSites.Trampolines.Length);
    }

    private static IEnumerable<NativeCallSiteUse> UnmanagedCallSites(WasmEmissionRequest request) =>
        request.Methods.Values
            .Concat(request.ConstructedMethods.Values)
            .SelectMany(static method => method.Header.Instructions
                .Where(static instruction => instruction.Operand is CilOperand.CallSite { Unmanaged: true })
                .Select(instruction => new NativeCallSiteUse(
                    ((CilOperand.CallSite)instruction.Operand).Signature,
                    method.Header.MethodInstance?.CanonicalName ?? method.Header.Method.Name,
                    instruction.Offset,
                    method.Header.Method.NativeMarshalling)));
}
