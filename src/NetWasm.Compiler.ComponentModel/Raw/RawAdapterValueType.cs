// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>
/// A canonical value type as a raw adapter binding describes it: the kind tree
/// the adapter writer serializes, with record field, flag and case names already
/// in their JavaScript form.
/// </summary>
internal sealed class RawAdapterValueType
{
    private static readonly FrozenDictionary<string, CanonicalAbiTypeKind> Kinds =
        new Dictionary<string, CanonicalAbiTypeKind>(StringComparer.Ordinal)
        {
            ["unit"] = CanonicalAbiTypeKind.Unit,
            ["bool"] = CanonicalAbiTypeKind.Bool,
            ["s8"] = CanonicalAbiTypeKind.S8,
            ["u8"] = CanonicalAbiTypeKind.U8,
            ["s16"] = CanonicalAbiTypeKind.S16,
            ["u16"] = CanonicalAbiTypeKind.U16,
            ["s32"] = CanonicalAbiTypeKind.S32,
            ["u32"] = CanonicalAbiTypeKind.U32,
            ["s64"] = CanonicalAbiTypeKind.S64,
            ["u64"] = CanonicalAbiTypeKind.U64,
            ["f32"] = CanonicalAbiTypeKind.F32,
            ["f64"] = CanonicalAbiTypeKind.F64,
            ["character"] = CanonicalAbiTypeKind.Character,
            ["text"] = CanonicalAbiTypeKind.Text,
            ["alias"] = CanonicalAbiTypeKind.Alias,
            ["list"] = CanonicalAbiTypeKind.List,
            ["record"] = CanonicalAbiTypeKind.Record,
            ["tuple"] = CanonicalAbiTypeKind.Tuple,
            ["option"] = CanonicalAbiTypeKind.Option,
            ["result"] = CanonicalAbiTypeKind.Result,
            ["variant"] = CanonicalAbiTypeKind.Variant,
            ["enum"] = CanonicalAbiTypeKind.Enum,
            ["flags"] = CanonicalAbiTypeKind.Flags,
            ["owned-resource"] = CanonicalAbiTypeKind.OwnedResource,
            ["borrowed-resource"] = CanonicalAbiTypeKind.BorrowedResource,
            ["stream"] = CanonicalAbiTypeKind.Stream,
            ["future"] = CanonicalAbiTypeKind.Future,
        }.ToFrozenDictionary(StringComparer.Ordinal);

    public required CanonicalAbiTypeKind Kind { get; init; }

    /// <summary>The aliased, listed or optional type, or a stream's or future's payload, if any.</summary>
    public RawAdapterValueType? Element { get; init; }

    public ImmutableArray<RawAdapterValueField> Fields { get; init; } = [];

    public ImmutableArray<RawAdapterValueCase> Cases { get; init; } = [];

    public RawAdapterValueType? Ok { get; init; }

    public RawAdapterValueType? Error { get; init; }

    public ImmutableArray<string> Flags { get; init; } = [];

    public int Count { get; init; }

    public int ResourceType { get; init; } = -1;

    /// <summary>The kind behind any aliases.</summary>
    public RawAdapterValueType Underlying => Kind == CanonicalAbiTypeKind.Alias ? Element!.Underlying : this;

    /// <summary>
    /// Whether JavaScript writes none as undefined, so a record may leave the field out. An option of an option
    /// needs a tag to tell its two empty values apart.
    /// </summary>
    public bool IsUntaggedOption =>
        Kind == CanonicalAbiTypeKind.Option && Element!.Underlying.Kind != CanonicalAbiTypeKind.Option;

    /// <summary>The cases of an option, result or variant, each with its payload type or null.</summary>
    public ImmutableArray<RawAdapterValueType?> SelectionTypes => Kind switch
    {
        CanonicalAbiTypeKind.Option => [null, Element],
        CanonicalAbiTypeKind.Result => [Ok, Error],
        _ => [.. Cases.Select(item => item.Type)],
    };

    /// <summary>Whether lowering a value of this type allocates guest memory.</summary>
    public bool Allocates => Kind switch
    {
        CanonicalAbiTypeKind.Text or CanonicalAbiTypeKind.List => true,
        CanonicalAbiTypeKind.Alias or CanonicalAbiTypeKind.Option => Element!.Allocates,
        CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple => Fields.Any(member => member.Type.Allocates),
        CanonicalAbiTypeKind.Result => Ok?.Allocates == true || Error?.Allocates == true,
        CanonicalAbiTypeKind.Variant => Cases.Any(item => item.Type?.Allocates == true),
        _ => false,
    };

    /// <summary>A structural identity for sharing generated code between equal types.</summary>
    public string Key => Kind switch
    {
        CanonicalAbiTypeKind.Alias or CanonicalAbiTypeKind.List or CanonicalAbiTypeKind.Option =>
            $"{Kind}({Element!.Key})",
        CanonicalAbiTypeKind.Record =>
            $"Record({string.Join(",", Fields.Select(member => $"{member.JavaScriptName}:{member.Type.Key}"))})",
        CanonicalAbiTypeKind.Tuple => $"Tuple({string.Join(",", Fields.Select(member => member.Type.Key))})",
        CanonicalAbiTypeKind.Result => $"Result({Ok?.Key ?? "_"},{Error?.Key ?? "_"})",
        CanonicalAbiTypeKind.Variant =>
            $"Variant({string.Join(",", Cases.Select(item => $"{item.Name}:{item.Type?.Key ?? "_"}"))})",
        CanonicalAbiTypeKind.Enum => $"Enum({string.Join(",", Cases.Select(item => item.Name))})",
        CanonicalAbiTypeKind.Flags => $"Flags({Count}:{string.Join(",", Flags)})",
        CanonicalAbiTypeKind.OwnedResource or CanonicalAbiTypeKind.BorrowedResource => $"{Kind}({ResourceType})",
        CanonicalAbiTypeKind.Stream or CanonicalAbiTypeKind.Future => $"{Kind}({Element?.Key ?? "_"})",
        _ => Kind.ToString(),
    };

    public static RawAdapterValueType Read(JsonElement value)
    {
        var name = value.GetProperty("kind").GetString()!;
        if (!Kinds.TryGetValue(name, out var kind))
        {
            throw new InvalidOperationException($"Raw adapter type '{name}' is unsupported.");
        }
        return kind switch
        {
            CanonicalAbiTypeKind.Alias or CanonicalAbiTypeKind.List or CanonicalAbiTypeKind.Option =>
                new() { Kind = kind, Element = Read(value.GetProperty("element")) },
            CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple => new()
            {
                Kind = kind,
                Fields = [.. value.GetProperty("fields").EnumerateArray().Select(field => new RawAdapterValueField(
                    field.TryGetProperty("javascriptName", out var fieldName) ? fieldName.GetString() : null,
                    Read(field.GetProperty("type"))))],
            },
            CanonicalAbiTypeKind.Result => new()
            {
                Kind = kind,
                Ok = ReadOptional(value.GetProperty("ok")),
                Error = ReadOptional(value.GetProperty("error")),
            },
            CanonicalAbiTypeKind.Variant or CanonicalAbiTypeKind.Enum => new()
            {
                Kind = kind,
                Cases = [.. value.GetProperty("cases").EnumerateArray().Select(item => new RawAdapterValueCase(
                    item.GetProperty("name").GetString()!,
                    ReadOptional(item.GetProperty("type"))))],
            },
            CanonicalAbiTypeKind.Flags => new()
            {
                Kind = kind,
                Count = value.GetProperty("count").GetInt32(),
                Flags = [.. value.GetProperty("flags").EnumerateArray()
                    .Select(flag => flag.GetProperty("javascriptName").GetString()!)],
            },
            CanonicalAbiTypeKind.OwnedResource or CanonicalAbiTypeKind.BorrowedResource => new()
            {
                Kind = kind,
                ResourceType = value.GetProperty("resourceType").GetInt32(),
            },
            CanonicalAbiTypeKind.Stream or CanonicalAbiTypeKind.Future =>
                new() { Kind = kind, Element = ReadOptional(value.GetProperty("element")) },
            _ => new() { Kind = kind },
        };
    }

    public static RawAdapterValueType? ReadOptional(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? null : Read(value);

    /// <summary>A tuple of the given types, as a function's parameters are passed.</summary>
    public static RawAdapterValueType Tuple(ImmutableArray<RawAdapterValueType> types) => new()
    {
        Kind = CanonicalAbiTypeKind.Tuple,
        Fields = [.. types.Select(type => new RawAdapterValueField(null, type))],
    };
}

internal sealed record RawAdapterValueField(string? JavaScriptName, RawAdapterValueType Type);

internal sealed record RawAdapterValueCase(string Name, RawAdapterValueType? Type);
