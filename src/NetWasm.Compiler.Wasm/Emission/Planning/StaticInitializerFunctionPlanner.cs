// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class StaticInitializerFunctionPlanner(
    ITypeDescriptorSource descriptors,
    ITypeRepository types) : IStaticInitializerFunctionPlanner
{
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
        foreach (var (key, guard) in data.StaticInitializerGuards.OrderBy(pair => pair.Value.Address))
        {
            var initializerIndex = guard.Direct is EntityKey definition
                ? functions.FunctionIndices.DirectMethods[definition].Value
                : functions.FunctionIndices.ConstructedMethods[guard.Constructed!].Value;
            initializers.Add(new(key, next, initializerIndex, guard.Address));
            guards[key] = guard with { FunctionIndex = OptionalFunctionIndex.At(next++) };
        }
        var planned = data with
        {
            StaticInitializerGuards = guards.ToImmutable(),
            StaticInitializerFunctions = new(initializers.ToImmutable(), null),
        };
        return request.Barebones ? planned : WithFailure(planned, next);
    }

    private ModuleDataPlan WithFailure(ModuleDataPlan data, int functionIndex)
    {
        var exception = descriptors.TypeDescriptors.Single(descriptor =>
            types.GetTypeDefinition(descriptor.Type).FullName == "System.Exception");
        var metadata = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(metadata, exception.TypeId);
        var metadataAddress = checked((data.StaticDataEnd + 3) & ~3);
        return data with
        {
            DataSegments = data.DataSegments.Add(new(metadataAddress, [.. metadata])),
            StaticDataEnd = checked(metadataAddress + metadata.Length),
            StaticInitializerFunctions = data.StaticInitializerFunctions! with { Failure = new(metadataAddress, functionIndex) },
        };
    }
}
