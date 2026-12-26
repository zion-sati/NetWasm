// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class ParameterTypeTableWriter(
    IDescriptorTypeIdResolver typeIds,
    IStaticDataAllocator allocator) : IParameterTypeTableWriter
{
    private readonly IDescriptorTypeIdResolver _typeIds = typeIds ?? throw new ArgumentNullException(nameof(typeIds));
    private readonly IStaticDataAllocator _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));

    public int Write(ImmutableArray<CliTypeIdentity> parameters, List<DataSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        if (parameters.IsEmpty)
        {
            return 0;
        }
        var bytes = new byte[parameters.Length * sizeof(int)];
        var address = _allocator.Allocate(
            new(StaticDataKind.ParameterTypes, string.Join(';', parameters.Select(static parameter => parameter.CanonicalName))),
            bytes.Length, sizeof(int));
        for (var index = 0; index < parameters.Length; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(index * sizeof(int)), _typeIds.Resolve(parameters[index]));
        }
        segments.Add(new DataSegment(address, [.. bytes]));
        return address;
    }
}
