// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

internal sealed class StringObjectEncoder : IStringObjectEncoder
{
    // The characters and the NUL after them, as CoreCLR lays a string out and the runtime allocates one: native code
    // given a pinned string reads up to it. The bytes start zero, so the NUL is written.
    public byte[] Encode(string value, int stringTypeId, WasmTargetLayout target)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(target);
        var characters = target.ObjectHeaderSize + sizeof(int);
        var bytes = new byte[ManagedTypeLayoutCompiler.Align(characters + (value.Length + 1) * sizeof(char), target.ObjectReferenceAlignment)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, stringTypeId);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(target.ObjectHeaderSize), value.Length);
        for (var index = 0; index < value.Length; index++)
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(characters + index * sizeof(char)), value[index]);
        return bytes;
    }
}
