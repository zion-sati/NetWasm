// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal sealed class DescriptorFieldWriter(
    IDescriptorFieldOffsetResolver offsets,
    WasmTargetLayout target) : IDescriptorFieldWriter
{
    private readonly IDescriptorFieldOffsetResolver _offsets = offsets ?? throw new ArgumentNullException(nameof(offsets));
    private readonly WasmTargetLayout _target = target ?? throw new ArgumentNullException(nameof(target));

    public void Write(byte[] descriptor, TypeDefinitionModel type, string fieldName, DescriptorValue value)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var offset = _offsets.Resolve(type, fieldName);
        if (!value.IsAddress || _target.AddressSize == sizeof(int))
        {
            BinaryPrimitives.WriteInt32LittleEndian(descriptor.AsSpan(offset), value.Value);
        }
        else
        {
            BinaryPrimitives.WriteInt64LittleEndian(descriptor.AsSpan(offset), value.Value);
        }
    }
}
