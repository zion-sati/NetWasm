// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>The canonical ABI's memory layout of a <see cref="RawAdapterValueType"/>, for modules with addresses of the given size.</summary>
internal sealed class RawAdapterValueLayoutPlanner(int addressSize)
{
    public int AddressSize { get; } = addressSize;

    public RawAdapterValueLayout Layout(RawAdapterValueType type) => type.Kind switch
    {
        CanonicalAbiTypeKind.Unit => new(0, 1, []),
        CanonicalAbiTypeKind.Bool or CanonicalAbiTypeKind.S8 or CanonicalAbiTypeKind.U8 => new(1, 1, []),
        CanonicalAbiTypeKind.S16 or CanonicalAbiTypeKind.U16 => new(2, 2, []),
        CanonicalAbiTypeKind.S32 or CanonicalAbiTypeKind.U32 or CanonicalAbiTypeKind.F32
            or CanonicalAbiTypeKind.Character or CanonicalAbiTypeKind.OwnedResource
            or CanonicalAbiTypeKind.BorrowedResource or CanonicalAbiTypeKind.Stream
            or CanonicalAbiTypeKind.Future => new(4, 4, []),
        CanonicalAbiTypeKind.S64 or CanonicalAbiTypeKind.U64 or CanonicalAbiTypeKind.F64 => new(8, 8, []),
        CanonicalAbiTypeKind.Text or CanonicalAbiTypeKind.List => new(checked(AddressSize * 2), AddressSize, []),
        CanonicalAbiTypeKind.Alias => Layout(type.Element!),
        CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple => RecordLayout(type),
        CanonicalAbiTypeKind.Option or CanonicalAbiTypeKind.Result or CanonicalAbiTypeKind.Variant =>
            VariantLayout(type.SelectionTypes),
        CanonicalAbiTypeKind.Enum => new(DiscriminantSize(type.Cases.Length), DiscriminantSize(type.Cases.Length), []),
        CanonicalAbiTypeKind.Flags => type.Count <= 8 ? new(1, 1, [])
            : type.Count <= 16 ? new(2, 2, [])
            : new(checked((int)Math.Ceiling(type.Count / 32d) * 4), 4, []),
        _ => throw new InvalidOperationException($"Raw adapter type '{type.Kind}' is unsupported."),
    };

    private RawAdapterValueLayout RecordLayout(RawAdapterValueType type)
    {
        var offsets = ImmutableArray.CreateBuilder<int>(type.Fields.Length);
        var offset = 0;
        var alignment = 1;
        foreach (var field in type.Fields)
        {
            var layout = Layout(field.Type);
            alignment = Math.Max(alignment, layout.Alignment);
            offset = Align(offset, layout.Alignment);
            offsets.Add(offset);
            offset = checked(offset + layout.Size);
        }
        return new(Align(offset, alignment), alignment, offsets.MoveToImmutable());
    }

    private RawAdapterValueLayout VariantLayout(ImmutableArray<RawAdapterValueType?> caseTypes)
    {
        var discriminant = DiscriminantSize(caseTypes.Length);
        var payloads = caseTypes.Where(type => type is not null).Select(type => Layout(type!)).ToArray();
        var payloadAlignment = payloads.Aggregate(1, (maximum, layout) => Math.Max(maximum, layout.Alignment));
        var payloadSize = payloads.Aggregate(0, (maximum, layout) => Math.Max(maximum, layout.Size));
        var alignment = Math.Max(discriminant, payloadAlignment);
        var payloadOffset = Align(discriminant, payloadAlignment);
        return new(
            Align(checked(payloadOffset + payloadSize), alignment),
            alignment,
            [],
            discriminant,
            payloadOffset);
    }

    private static int DiscriminantSize(int cases) => cases <= 256 ? 1 : cases <= 65536 ? 2 : 4;

    private static int Align(int value, int alignment) => checked((value + alignment - 1) / alignment * alignment);
}
