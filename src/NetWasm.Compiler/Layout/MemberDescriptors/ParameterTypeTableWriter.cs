// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class ParameterTypeTableWriter(
    IDescriptorTypeIdResolver typeIds,
    ManagedStaticDataBuildState state) : IParameterTypeTableWriter
{
    private readonly IDescriptorTypeIdResolver _typeIds = typeIds ?? throw new ArgumentNullException(nameof(typeIds));
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));

    public int Write(ImmutableArray<CliTypeIdentity> parameters, List<DataSegment> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        if (parameters.IsEmpty)
        {
            return 0;
        }
        _state.Cursor = ManagedTypeLayoutCompiler.Align(_state.Cursor, sizeof(int));
        var address = _state.Cursor;
        var bytes = new byte[parameters.Length * sizeof(int)];
        for (var index = 0; index < parameters.Length; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(index * sizeof(int)), _typeIds.Resolve(parameters[index]));
        }
        segments.Add(new DataSegment(address, [.. bytes]));
        _state.Cursor += bytes.Length;
        return address;
    }
}
