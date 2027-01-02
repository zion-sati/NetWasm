// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IWasmModulePlanInvariantValidator
{
    void Validate(
        WasmEmissionRequest request,
        ImmutableArray<StructuredMethodEmission> methodEmissions,
        WasmModulePlan plan);
}

internal sealed class WasmModulePlanInvariantValidator :
    IWasmModulePlanInvariantValidator
{
    public void Validate(
        WasmEmissionRequest request,
        ImmutableArray<StructuredMethodEmission> methodEmissions,
        WasmModulePlan plan)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(plan);
        var indices = new HashSet<int>();
        var expected = plan.RuntimeImports.Length + plan.InteropImports.Imports.Length;
        foreach (var method in request.JSImportMethods)
        {
            if (!plan.FunctionIndices.ImportedMethods.TryGetValue(method.Key, out var index))
            {
                throw Invalid($"import '{method.Key}' has no function index");
            }
            RequireIndex(index.Value, expected++, indices, "import");
        }
        foreach (var group in request.WitImportMethods
                     .GroupBy(method => method.WitImport!.Identity))
        {
            var groupIndex = expected++;
            foreach (var method in group)
            {
                if (!plan.FunctionIndices.ImportedMethods.TryGetValue(
                        method.Key,
                        out var index))
                {
                    throw Invalid($"import '{method.Key}' has no function index");
                }
                if (index.Value != groupIndex)
                {
                    throw Invalid(
                        $"canonical import '{group.Key}' does not share function index {groupIndex}");
                }
            }
            RequireIndex(groupIndex, groupIndex, indices, "canonical import");
        }
        var expectedNativeMethods = request.MethodInstances.Values
            .Where(method => method.Definition.NativeImport is not null)
            .DistinctBy(method => method.Definition.Key)
            .OrderBy(method => method.CanonicalName, StringComparer.Ordinal)
            .ToArray();
        if (!plan.NativeImports.Methods.Select(import => import.Method).SequenceEqual(expectedNativeMethods))
            throw Invalid("native imports do not match reached native methods in canonical order");
        // Methods that declare one native symbol share its import.
        foreach (var import in plan.NativeImports.Methods)
        {
            if (!plan.FunctionIndices.ImportedMethods.TryGetValue(import.Method.Definition.Key, out var index))
                throw Invalid("native import has no function index");
            var position = plan.NativeImports.ImportPositions[import.Method.Definition.Key];
            if (index.Value != expected + position)
                throw Invalid("native import function index does not follow its symbol's position");
        }
        for (var position = 0; position < plan.NativeImports.Imports.Length; position++)
        {
            RequireIndex(expected + position, expected + position, indices, "native import");
        }
        expected += plan.NativeImports.Imports.Length;
        var expectedCallbacks = request.NativeCallbacks.Values
            .OrderBy(method => method.CanonicalName, StringComparer.Ordinal)
            .ToArray();
        if (!plan.NativeCallbacks.Methods
            .Select(callback => callback.Method)
            .SequenceEqual(expectedCallbacks))
        {
            throw Invalid(
                "native callbacks do not match reached callback methods in canonical order");
        }
        foreach (var callback in plan.NativeCallbacks.Methods)
        {
            if (callback.IsAddressTaken !=
                request.AddressedNativeCallbacks.Contains(callback.Method.CanonicalName))
            {
                throw Invalid("native callback address ownership does not match reachability");
            }
            if (callback.GetterIndex is { } getterIndex)
            {
                RequireIndex(getterIndex.Value, expected++, indices, "callback getter");
            }
        }
        // The unmanaged calli trampolines follow the getters, one per physical signature (issue 226).
        foreach (var trampoline in plan.NativeImports.CallSites.Trampolines)
        {
            RequireIndex(trampoline.Index.Value, expected++, indices, "unmanaged call trampoline");
        }
        var constructedIdentities = request.ConstructedMethods.Keys
            .ToHashSet(StringComparer.Ordinal);
        var expectedMethods = methodEmissions
            .Where(method => !constructedIdentities.Contains(method.Identity.CanonicalName))
            .Select(method => new ManagedDefinitionEmission(
                method.Identity,
                method.Method.Header.Method.Key))
            .OrderBy(method => method.Identity.CanonicalName, StringComparer.Ordinal)
            .ToArray();
        if (!plan.OrderedMethods.SequenceEqual(expectedMethods))
        {
            throw Invalid("direct method order is not canonical");
        }
        foreach (var method in plan.OrderedMethods)
        {
            if (!plan.FunctionIndices.DirectMethods.TryGetValue(method.MethodKey, out var index))
            {
                throw Invalid($"direct method '{method}' has no function index");
            }
            RequireIndex(index.Value, expected++, indices, "direct method");
        }
        var expectedConstructed = request.ConstructedMethods.Keys
            .OrderBy(key => key, StringComparer.Ordinal)
            .Select(key => new ManagedMethodIdentity(key))
            .ToArray();
        if (!plan.OrderedConstructedMethods.SequenceEqual(expectedConstructed))
        {
            throw Invalid("constructed method order is not canonical");
        }
        foreach (var method in plan.OrderedConstructedMethods)
        {
            if (!plan.FunctionIndices.ConstructedMethods.TryGetValue(method.CanonicalName, out var index))
            {
                throw Invalid($"constructed method '{method}' has no function index");
            }
            RequireIndex(index.Value, expected++, indices, "constructed method");
        }
        RequireOptional(
            plan.FunctionIndices.ManagedThrowFunctionIndex,
            ref expected,
            indices,
            "managed throw function");
        RequireOptional(
            plan.FunctionIndices.ManagedRethrowFunctionIndex,
            ref expected,
            indices,
            "managed rethrow function");
        if (plan.FunctionIndices.FirstRuledOutThrow.IsPresent)
        {
            for (var ruledOut = RuledOutExceptions.None + 1; ruledOut <= RuledOutExceptions.All; ruledOut++)
                RequireIndex(plan.FunctionIndices.GetRuledOutThrow(ruledOut).Value, expected++, indices, "ruled-out throw function");
        }
        foreach (var invoke in plan.DelegateInvokes)
        {
            var index = plan.FunctionIndices.GetDelegateInvokeHelper(
                invoke.DeclaringType.CanonicalName);
            RequireIndex(index.Value, expected++, indices, "delegate invoke helper");
        }
        foreach (var invoke in plan.DelegateInvokes)
        {
            var index = plan.FunctionIndices.GetDelegateMulticastHelper(
                invoke.DeclaringType.CanonicalName);
            RequireIndex(index.Value, expected++, indices, "delegate multicast helper");
        }
        if (plan.FunctionIndices.DirectMethods.Count != plan.OrderedMethods.Length ||
            plan.FunctionIndices.ConstructedMethods.Count !=
                plan.OrderedConstructedMethods.Length ||
            plan.FunctionIndices.DelegateInvokeHelpers.Count !=
                plan.DelegateInvokes.Length ||
            plan.FunctionIndices.DelegateMulticastHelpers.Count !=
                plan.DelegateInvokes.Length ||
            plan.FunctionIndices.SharedVirtualDispatches.Count !=
                plan.SharedVirtualDispatches.Length ||
            plan.FunctionIndices.ImportedMethods.Count !=
                request.JSImportMethods.Length + request.WitImportMethods.Length + plan.NativeImports.Methods.Length)
        {
            throw Invalid("function-index maps contain an omitted or unplanned entry");
        }
    }

    private static void RequireOptional(
        OptionalFunctionIndex index,
        ref int expected,
        HashSet<int> indices,
        string kind)
    {
        if (!index.IsPresent)
        {
            return;
        }
        RequireIndex(index.Value, expected++, indices, kind);
    }

    private static void RequireIndex(
        int actual,
        int expected,
        HashSet<int> indices,
        string kind)
    {
        if (actual < 0 || actual != expected || !indices.Add(actual))
        {
            throw Invalid(
                $"{kind} function index {actual} is negative, duplicated, or not the expected index {expected}");
        }
    }

    private static InvalidOperationException Invalid(string message) => new(
        $"Compiler invariant failed before Wasm serialization: {message}.");
}
