// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

// A member's descriptor object: its CoreLib type and layout, and where it lies.
internal readonly record struct DescriptorReservation<T>(
    T Value,
    TypeDefinitionModel Type,
    ObjectLayout Layout,
    int Address)
{
    // The object with only its type id set.
    internal byte[] CreateObject()
    {
        var bytes = new byte[Layout.Size];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, Layout.TypeId.Value);
        return bytes;
    }
}
