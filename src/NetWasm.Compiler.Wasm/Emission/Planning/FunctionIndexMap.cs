// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal readonly record struct WasmFunctionIndex(int Value);

internal readonly record struct OptionalFunctionIndex(WasmFunctionIndex? Index)
{
    public static OptionalFunctionIndex Missing => new(null);

    public bool IsPresent => Index.HasValue;

    public int Value => Index?.Value ?? throw new InvalidOperationException(
        "optional Wasm function is not present in module plan");

    public static OptionalFunctionIndex At(int index) => new(new(index));
}

internal sealed record FunctionIndexMap(
    ImmutableDictionary<EntityKey, WasmFunctionIndex> DirectMethods,
    ImmutableDictionary<string, WasmFunctionIndex> ConstructedMethods,
    ImmutableDictionary<string, WasmFunctionIndex> DelegateInvokeHelpers,
    ImmutableDictionary<EntityKey, WasmFunctionIndex> ImportedMethods)
{
    public OptionalFunctionIndex ManagedThrowFunctionIndex { get; init; } =
        OptionalFunctionIndex.Missing;

    public OptionalFunctionIndex ManagedRethrowFunctionIndex { get; init; } =
        OptionalFunctionIndex.Missing;

    // The first of the functions that trap on an exception a proof ruled out, one for each set of RuledOutExceptions in
    // the order of their values, when the module verifies its proofs.
    public OptionalFunctionIndex FirstRuledOutThrow { get; init; } = OptionalFunctionIndex.Missing;

    public OptionalFunctionIndex GetRuledOutThrow(RuledOutExceptions ruledOut)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual((int)ruledOut, (int)RuledOutExceptions.None, nameof(ruledOut));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)ruledOut, (int)RuledOutExceptions.All, nameof(ruledOut));
        return OptionalFunctionIndex.At(FirstRuledOutThrow.Value + (int)ruledOut - 1);
    }

    // Each delegate type's multicast function, which its invoke function calls for a
    // delegate with an invocation list.
    public ImmutableDictionary<string, WasmFunctionIndex> DelegateMulticastHelpers { get; init; } =
        ImmutableDictionary<string, WasmFunctionIndex>.Empty;

    // Managed-ABI forwarders for JSImport methods that a delegate binds directly.
    public ImmutableDictionary<EntityKey, WasmFunctionIndex> JSImportForwarders { get; init; } =
        ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty;

    // A delegate's Invoke has no function of its own: a delegate that binds it, converted from
    // another delegate, takes the address of its type's invoke helper. Keyed by definition, and
    // by canonical name for a generic delegate's.
    public ImmutableDictionary<EntityKey, WasmFunctionIndex> DelegateInvokeMethods { get; init; } =
        ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty;

    public ImmutableDictionary<string, WasmFunctionIndex> ConstructedDelegateInvokeMethods { get; init; } =
        ImmutableDictionary<string, WasmFunctionIndex>.Empty;

    // Each shared virtual dispatch function, by the canonical name of the declaration it dispatches.
    public ImmutableDictionary<string, WasmFunctionIndex> SharedVirtualDispatches { get; init; } =
        ImmutableDictionary<string, WasmFunctionIndex>.Empty;

    // The index each function has in the running program the module takes the place of, by its index here; empty where it
    // starts by itself (IFunctionNumberer).
    public ImmutableDictionary<int, int> RunningIndices { get; init; } = ImmutableDictionary<int, int>.Empty;

    // What a function pointer to the function holds.
    public int GetAddress(WasmFunctionIndex function) => RunningIndices.GetValueOrDefault(function.Value, function.Value);

    public bool TryGetMethod(EntityKey method, out WasmFunctionIndex index) =>
        DirectMethods.TryGetValue(method, out index) ||
        JSImportForwarders.TryGetValue(method, out index) ||
        DelegateInvokeMethods.TryGetValue(method, out index) ||
        ImportedMethods.TryGetValue(method, out index);

    public bool TryGetInteropImport(EntityKey method, out WasmFunctionIndex index) =>
        ImportedMethods.TryGetValue(method, out index);

    public bool TryGetConstructedMethod(string method, out WasmFunctionIndex index) =>
        ConstructedMethods.TryGetValue(method, out index) ||
        ConstructedDelegateInvokeMethods.TryGetValue(method, out index);

    public WasmFunctionIndex GetDelegateInvokeHelper(string delegateType) =>
        DelegateInvokeHelpers[delegateType];

    public WasmFunctionIndex GetDelegateMulticastHelper(string delegateType) =>
        DelegateMulticastHelpers[delegateType];
}
