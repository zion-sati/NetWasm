// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// What a static initializer throws is wrapped, and every later use of its type throws the same again.
internal sealed class StaticInitializerFailurePlanner(
    ITypeDescriptorSource descriptors,
    ITypeRepository types,
    IStaticDataAllocatorFactory allocators) : IStaticInitializerFailurePlanner
{
    private readonly ITypeDescriptorSource _descriptors = descriptors ?? throw new ArgumentNullException(nameof(descriptors));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IStaticDataAllocatorFactory _allocators = allocators ?? throw new ArgumentNullException(nameof(allocators));

    public ModuleDataPlan Plan(ModuleDataPlan data, int functionIndex, WasmEmissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(request);
        var exception = _descriptors.TypeDescriptors.Single(descriptor =>
            _types.GetTypeDefinition(descriptor.Type).FullName == "System.Exception");
        var metadata = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(metadata, exception.TypeId.Value);
        var space = new StaticDataSpace(data.StaticDataEnd) { Kept = request.Numbers.StaticData };
        var metadataAddress = _allocators.Create(space).Allocate(new(StaticDataKind.StaticInitializerFailure, ""), metadata.Length, sizeof(int));
        return data with
        {
            DataSegments = data.DataSegments.Add(new(metadataAddress, [.. metadata])),
            Placements = [.. data.Placements, .. space.Placed],
            StaticDataEnd = space.Next,
            StaticInitializerFunctions = data.StaticInitializerFunctions! with { Failure = new(metadataAddress, functionIndex, request.EmitStackTrace) },
        };
    }
}
