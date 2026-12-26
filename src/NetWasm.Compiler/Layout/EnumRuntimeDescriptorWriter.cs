// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Layout;

/// <summary>
/// Writes a versioned descriptor whose optional value and name arrays have the target machine's native pointer width,
/// after the data laid out so far, and returns its address.
/// </summary>
internal sealed class EnumRuntimeDescriptorWriter(
    ManagedStaticDataBuildState state,
    IStaticDataAllocator allocator,
    WasmTargetLayout target) : IEnumRuntimeDescriptorWriter
{
    private readonly ManagedStaticDataBuildState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly IStaticDataAllocator _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));
    private readonly WasmTargetLayout _target = target ?? throw new ArgumentNullException(nameof(target));

    public int Write(
        PendingEnumMetadata pending,
        int underlyingTypeCode,
        ImmutableArray<EnumMetadataMemberLayout> members)
    {
        ArgumentNullException.ThrowIfNull(pending);
        var headerSize = checked(16 + (2 * _target.AddressSize));
        var hasValues = (pending.Payload & EnumMetadataPayload.Values) != 0;
        var hasNames = (pending.Payload & EnumMetadataPayload.Names) != 0;
        // Offsets from the descriptor's start, which is aligned for the widest of what it holds.
        var valuesOffset = hasValues && members.Length != 0
            ? ManagedTypeLayoutCompiler.Align(headerSize, sizeof(ulong))
            : 0;
        var afterValues = valuesOffset == 0
            ? headerSize
            : checked(valuesOffset + (members.Length * sizeof(ulong)));
        var namesOffset = hasNames && members.Length != 0
            ? ManagedTypeLayoutCompiler.Align(afterValues, _target.ObjectReferenceAlignment)
            : 0;
        var bytes = new byte[namesOffset == 0
            ? afterValues
            : checked(namesOffset + (members.Length * _target.AddressSize))];
        var address = _allocator.Allocate(new(StaticDataKind.EnumDescriptor, pending.EnumType.CanonicalName), bytes.Length, sizeof(long));

        BinaryPrimitives.WriteInt32LittleEndian(bytes, 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), underlyingTypeCode);
        BinaryPrimitives.WriteInt32LittleEndian(
            bytes.AsSpan(8),
            (pending.IsFlags ? 1 : 0) | (hasValues ? 2 : 0) | (hasNames ? 4 : 0));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), members.Length);
        WriteAddress(bytes.AsSpan(16), valuesOffset == 0 ? 0 : address + valuesOffset);
        WriteAddress(bytes.AsSpan(16 + _target.AddressSize), namesOffset == 0 ? 0 : address + namesOffset);

        for (var index = 0; index < members.Length; index++)
        {
            if (hasValues)
            {
                BinaryPrimitives.WriteUInt64LittleEndian(
                    bytes.AsSpan(valuesOffset + (index * sizeof(ulong))),
                    members[index].RawValue);
            }
            if (hasNames)
            {
                WriteAddress(
                    bytes.AsSpan(namesOffset + (index * _target.AddressSize)),
                    members[index].NameLayout.Address.Value);
            }
        }

        _state.Segments.Add(new DataSegment(address, [.. bytes]));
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
