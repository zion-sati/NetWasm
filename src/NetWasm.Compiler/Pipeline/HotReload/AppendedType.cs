// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json.Serialization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>A type an edit added, the number the running program knows it by, and how its values, objects and fields lie.</summary>
internal sealed record AppendedType([property: JsonRequired, JsonConverter(typeof(TypeIdentityJsonConverter))] CliTypeIdentity Identity, int TypeId,
    ImmutableArray<AppendedLayout> Layouts)
{
    // The definition of a type of which the program had none; null for another instantiation of a generic type it has, and for an array.
    [JsonRequired]
    public EntityKey? Definition { get; init; }

    // Whether no object can be of the very type, as of a static class or a ref struct.
    [JsonRequired]
    public bool IsAbstract { get; init; }

    [JsonRequired]
    public bool IsDelegate { get; init; }

    // Where its Type object is; null in a program that has none.
    public int? TypeObject { get; init; }
}

/// <summary>What the compile answers about a layout or an address from now on, as it keeps its other answers (UnitKeptLayouts).</summary>
internal sealed record AppendedLayout(UnitQueryKind Kind, string Key, byte[] Answer)
{
    // A layout's encoding ends in no list others share, so its head is the whole of it.
    public static AppendedLayout Of(UnitQueryKind kind, string key, object layout) =>
        new(kind, key, UnitAnswerCodec.Encode(kind, key, layout)!.Value.Head.ToArray());
}
