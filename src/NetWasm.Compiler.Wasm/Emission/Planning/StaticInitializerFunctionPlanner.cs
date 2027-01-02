// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class StaticInitializerFunctionPlanner(IStaticInitializerFailurePlanner failures) : IStaticInitializerFunctionPlanner
{
    private readonly IStaticInitializerFailurePlanner _failures = failures ?? throw new ArgumentNullException(nameof(failures));

    public ModuleDataPlan Build(WasmEmissionRequest request, WasmModulePlan functions, ModuleDataPlan data)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(data);
        if (data.StaticInitializerGuards.Count == 0)
            return data;

        var guards = ImmutableDictionary.CreateRange(StringComparer.Ordinal, data.StaticInitializerGuards).ToBuilder();
        var initializers = ImmutableArray.CreateBuilder<StaticInitializerFunction>();
        var next = functions.StaticInitializerFunctionBase;
        foreach (var (key, guard) in data.StaticInitializerGuards.OrderBy(pair => pair.Value.Address.Value))
        {
            var initializerIndex = guard.Direct is EntityKey definition
                ? functions.FunctionIndices.DirectMethods[definition].Value
                : functions.FunctionIndices.ConstructedMethods[guard.Constructed!].Value;
            initializers.Add(new(key, next, initializerIndex, guard.Address.Value));
            guards[key] = guard with { FunctionIndex = OptionalFunctionIndex.At(next++) };
        }
        var planned = data with
        {
            StaticInitializerGuards = guards.ToImmutable(),
            StaticInitializerFunctions = new(initializers.ToImmutable(), null),
        };
        return _failures.Plan(planned, next, request);
    }
}
