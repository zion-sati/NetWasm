// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class FunctionIndexRelocator : IFunctionIndexRelocator
{
    public InstructionModuleTarget Relocate(InstructionModuleTarget target, ImmutableDictionary<int, int> functions)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(functions);
        var (map, data) = (target.FunctionIndices, target.ModuleData);
        return target with
        {
            FunctionIndices = new(Moved(map.DirectMethods), Moved(map.ConstructedMethods), Moved(map.DelegateInvokeHelpers), Moved(map.ImportedMethods))
            {
                ManagedThrowFunctionIndex = MovedOptional(map.ManagedThrowFunctionIndex),
                ManagedRethrowFunctionIndex = MovedOptional(map.ManagedRethrowFunctionIndex),
                FirstRuledOutThrow = MovedOptional(map.FirstRuledOutThrow),
                DelegateMulticastHelpers = Moved(map.DelegateMulticastHelpers),
                JSImportForwarders = Moved(map.JSImportForwarders),
                DelegateInvokeMethods = Moved(map.DelegateInvokeMethods),
                ConstructedDelegateInvokeMethods = Moved(map.ConstructedDelegateInvokeMethods),
                SharedVirtualDispatches = Moved(map.SharedVirtualDispatches),
            },
            ModuleData = data with
            {
                StaticInitializerGuards = data.StaticInitializerGuards.ToImmutableDictionary(static guard => guard.Key,
                    guard => guard.Value with { FunctionIndex = MovedOptional(guard.Value.FunctionIndex) }, StringComparer.Ordinal),
                StaticInitializerFunctions = data.StaticInitializerFunctions is { } initializers ? MovedPlan(initializers) : null,
            },
        };

        ImmutableDictionary<TKey, WasmFunctionIndex> Moved<TKey>(ImmutableDictionary<TKey, WasmFunctionIndex> indices) where TKey : notnull =>
            indices.SetItems(indices.Select(function => KeyValuePair.Create(function.Key, new WasmFunctionIndex(functions[function.Value.Value]))));

        StaticInitializerFunctionPlan MovedPlan(StaticInitializerFunctionPlan plan) => new([.. plan.Initializers.Select(initializer => initializer with
        {
            FunctionIndex = functions[initializer.FunctionIndex],
            InitializerIndex = functions[initializer.InitializerIndex],
        })], plan.Failure is { } failure ? failure with { FunctionIndex = functions[failure.FunctionIndex] } : null);

        OptionalFunctionIndex MovedOptional(OptionalFunctionIndex index) =>
            index.IsPresent ? OptionalFunctionIndex.At(functions[index.Value]) : OptionalFunctionIndex.Missing;
    }
}
