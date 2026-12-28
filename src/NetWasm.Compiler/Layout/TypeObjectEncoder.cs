// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal sealed class TypeObjectEncoder : ITypeObjectEncoder
{
    public byte[] Encode(ObjectLayout facade, int typeId, WasmTargetLayout target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var bytes = new byte[ManagedTypeLayoutCompiler.Align(facade.Size, target.ObjectReferenceAlignment)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, facade.TypeId.Value);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(target.ObjectHeaderSize), typeId);
        return bytes;
    }
}
