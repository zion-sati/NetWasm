// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

/// <summary>
/// Writes a versioned descriptor whose optional value and name arrays have the target machine's native pointer width,
/// after the data laid out so far, and returns its address.
/// </summary>
internal sealed class EnumRuntimeDescriptorWriter(
    ManagedStaticDataBuildState state,
    WasmTargetLayout target) : IEnumRuntimeDescriptorWriter
{
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly WasmTargetLayout _target = target ?? throw new ArgumentNullException(nameof(target));

    public int Write(
        PendingEnumMetadata pending,
        int underlyingTypeCode,
        ImmutableArray<EnumMetadataMemberLayout> members)
    {
        ArgumentNullException.ThrowIfNull(pending);
        var address = ManagedTypeLayoutCompiler.Align(_state.Cursor, sizeof(long));
        var headerSize = checked(16 + (2 * _target.AddressSize));
        var hasValues = (pending.Payload & EnumMetadataPayload.Values) != 0;
        var hasNames = (pending.Payload & EnumMetadataPayload.Names) != 0;
        var valuesAddress = hasValues && members.Length != 0
            ? ManagedTypeLayoutCompiler.Align(address + headerSize, sizeof(ulong))
            : 0;
        var afterValues = valuesAddress == 0
            ? address + headerSize
            : checked(valuesAddress + (members.Length * sizeof(ulong)));
        var namesAddress = hasNames && members.Length != 0
            ? ManagedTypeLayoutCompiler.Align(afterValues, _target.ObjectReferenceAlignment)
            : 0;
        var endAddress = namesAddress == 0
            ? afterValues
            : checked(namesAddress + (members.Length * _target.AddressSize));
        var bytes = new byte[checked(endAddress - address)];

        BinaryPrimitives.WriteInt32LittleEndian(bytes, 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), underlyingTypeCode);
        BinaryPrimitives.WriteInt32LittleEndian(
            bytes.AsSpan(8),
            (pending.IsFlags ? 1 : 0) | (hasValues ? 2 : 0) | (hasNames ? 4 : 0));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), members.Length);
        WriteAddress(bytes.AsSpan(16), valuesAddress);
        WriteAddress(bytes.AsSpan(16 + _target.AddressSize), namesAddress);

        for (var index = 0; index < members.Length; index++)
        {
            if (hasValues)
            {
                BinaryPrimitives.WriteUInt64LittleEndian(
                    bytes.AsSpan(valuesAddress - address + (index * sizeof(ulong))),
                    members[index].RawValue);
            }
            if (hasNames)
            {
                WriteAddress(
                    bytes.AsSpan(namesAddress - address + (index * _target.AddressSize)),
                    members[index].NameLayout.Address);
            }
        }

        _state.Segments.Add(new DataSegment(address, [.. bytes]));
        _state.Cursor = endAddress;
        return address;
    }

    private void WriteAddress(Span<byte> destination, int value)
    {
        if (_target.AddressSize == sizeof(int))
        {
            BinaryPrimitives.WriteInt32LittleEndian(destination, value);
            return;
        }

        BinaryPrimitives.WriteInt64LittleEndian(destination, value);
    }
}
