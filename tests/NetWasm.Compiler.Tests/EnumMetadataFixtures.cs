// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests;

// The pending enum metadata and the readers of what is written for it that the enum metadata tests share.
internal static class EnumMetadataFixtures
{
    private static readonly AssemblyIdentity Assembly = new("EnumMetadataFixtures");

    public static readonly CliTypeIdentity IntegerType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    public static PendingEnumMetadata Pending(
        int typeId,
        EnumMetadataPayload payload,
        CliTypeIdentity? underlying = null,
        bool isFlags = false,
        bool isOpen = false,
        params EnumMemberModel[] members) => new(
            new EntityKey(Assembly, 0x02000000 + typeId),
            CliTypeIdentity.Named(Assembly, "Tests", "Enum" + typeId, isValueType: true, CliValueKind.ValueType),
            typeId,
            underlying ?? IntegerType,
            isFlags,
            isOpen,
            [.. members],
            payload);

    public static int ReadInt32(ImmutableArray<byte> bytes, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, sizeof(int)));

    public static ulong ReadUInt64(ImmutableArray<byte> bytes, int offset) =>
        BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(offset, sizeof(ulong)));

    public static long ReadAddress(ImmutableArray<byte> bytes, int offset, int size) => size == sizeof(int)
        ? ReadInt32(bytes, offset)
        : BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(offset, sizeof(long)));
}
