// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>The core values the canonical ABI passes a <see cref="RawAdapterValueType"/> as, for modules with addresses of the given size.</summary>
internal sealed class RawAdapterValueFlattener(int addressSize)
{
    private readonly string _addressType = addressSize == 8 ? "i64" : "i32";

    public ImmutableArray<string> Flatten(RawAdapterValueType type) => type.Kind switch
    {
        CanonicalAbiTypeKind.Unit => [],
        CanonicalAbiTypeKind.S64 or CanonicalAbiTypeKind.U64 => ["i64"],
        CanonicalAbiTypeKind.F32 => ["f32"],
        CanonicalAbiTypeKind.F64 => ["f64"],
        CanonicalAbiTypeKind.Text or CanonicalAbiTypeKind.List => [_addressType, _addressType],
        CanonicalAbiTypeKind.Alias => Flatten(type.Element!),
        CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple => [.. type.Fields.SelectMany(field => Flatten(field.Type))],
        CanonicalAbiTypeKind.Option or CanonicalAbiTypeKind.Result or CanonicalAbiTypeKind.Variant =>
            FlattenVariant(type.SelectionTypes),
        CanonicalAbiTypeKind.Flags => [.. Enumerable.Repeat("i32", Math.Max(1, (int)Math.Ceiling(type.Count / 32d)))],
        _ => ["i32"],
    };

    /// <summary>A variant's flat slots after its discriminant.</summary>
    public ImmutableArray<string> JoinedSlots(ImmutableArray<RawAdapterValueType?> caseTypes) =>
        FlattenVariant(caseTypes)[1..];

    private ImmutableArray<string> FlattenVariant(ImmutableArray<RawAdapterValueType?> caseTypes)
    {
        var payloads = caseTypes.Select(type => type is null ? [] : Flatten(type)).ToArray();
        var width = payloads.Aggregate(0, (maximum, payload) => Math.Max(maximum, payload.Length));
        var flattened = ImmutableArray.CreateBuilder<string>(width + 1);
        flattened.Add("i32");
        for (var index = 0; index < width; index++)
        {
            flattened.Add(payloads.Where(payload => index < payload.Length)
                .Select(payload => payload[index])
                .Aggregate(Join));
        }
        return flattened.MoveToImmutable();
    }

    private static string Join(string left, string right) =>
        left == right ? left
        : left == "i64" || right == "i64" ? "i64"
        : left is "f32" or "f64" && right is "f32" or "f64" ? "f64"
        : left is "i32" or "f32" && right is "i32" or "f32" ? "i32"
        : "i64";
}
