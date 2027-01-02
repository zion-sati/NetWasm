// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal sealed class FunctionIndexAllocator : IFunctionIndexAllocator
{
    public FunctionIndexAllocation Allocate(FunctionImportPlan imports, DefinedFunctions functions)
    {
        ArgumentNullException.ThrowIfNull(imports);
        ArgumentNullException.ThrowIfNull(functions);
        var (methods, constructedMethods) = functions.Definitions;
        var delegateInvokes = functions.DelegateInvokes;
        var firstConstructed = imports.EndIndex + methods.Length;
        var managedThrow = firstConstructed + constructedMethods.Length;
        var managedRethrow = managedThrow + (functions.Throws ? 1 : 0);
        var firstRuledOutThrow = managedRethrow + (functions.Rethrows ? 1 : 0);
        var firstInvoke = firstRuledOutThrow + (functions.VerifiesProofs ? (int)RuledOutExceptions.All : 0);
        var firstMulticast = firstInvoke + delegateInvokes.Length;
        var firstSharedDispatch = firstMulticast + delegateInvokes.Length;
        var invokeHelpers = ByName(delegateInvokes, static method => method.DeclaringType.CanonicalName, firstInvoke);
        return new(
            new(
                methods
                    .Select((method, index) => (method.MethodKey, Index: new WasmFunctionIndex(imports.EndIndex + index)))
                    .ToImmutableDictionary(static item => item.MethodKey, static item => item.Index),
                ByName(constructedMethods, static identity => identity.CanonicalName, firstConstructed),
                invokeHelpers,
                imports.Methods)
            {
                ManagedThrowFunctionIndex = functions.Throws ? OptionalFunctionIndex.At(managedThrow) : OptionalFunctionIndex.Missing,
                ManagedRethrowFunctionIndex = functions.Rethrows ? OptionalFunctionIndex.At(managedRethrow) : OptionalFunctionIndex.Missing,
                FirstRuledOutThrow = functions.VerifiesProofs ? OptionalFunctionIndex.At(firstRuledOutThrow) : OptionalFunctionIndex.Missing,
                DelegateMulticastHelpers = ByName(delegateInvokes, static method => method.DeclaringType.CanonicalName, firstMulticast),
                SharedVirtualDispatches = ByName(
                    functions.SharedVirtualDispatches, static dispatch => dispatch.Declaration.CanonicalName, firstSharedDispatch),
                DelegateInvokeMethods = delegateInvokes
                    .Where(static method => !method.IsConstructed)
                    .ToImmutableDictionary(static method => method.Definition.Key, method => invokeHelpers[method.DeclaringType.CanonicalName]),
                ConstructedDelegateInvokeMethods = delegateInvokes
                    .Where(static method => method.IsConstructed)
                    .ToImmutableDictionary(static method => method.CanonicalName,
                        method => invokeHelpers[method.DeclaringType.CanonicalName], StringComparer.Ordinal),
            },
            firstSharedDispatch + functions.SharedVirtualDispatches.Length);
    }

    private static ImmutableDictionary<string, WasmFunctionIndex> ByName<T>(
        ImmutableArray<T> functions, Func<T, string> name, int firstIndex) =>
        functions
            .Select((function, index) => (Name: name(function), Index: new WasmFunctionIndex(firstIndex + index)))
            .ToImmutableDictionary(static item => item.Name, static item => item.Index, StringComparer.Ordinal);
}
