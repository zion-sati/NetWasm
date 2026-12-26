// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>The types of the document, and the TypeScript names of the interfaces that are declared, by their ids.</summary>
internal sealed record WasiTypeScope(
    ImmutableArray<WitTypeDefinition> Types,
    ImmutableDictionary<int, string> Interfaces)
{
    /// <summary>Whether the types are of what the host gives the app, which it writes in one form of those it accepts.</summary>
    public bool Given { get; init; }

    /// <summary>Whether a stream the host gives has all of its data already, so that the app need not wait for it.</summary>
    public bool WholeStreams { get; init; }

    /// <summary>What the WIT JSON has for a type of the kind, or null for a type that is another.</summary>
    public JsonElement? Find(WitTypeReference? type, string kind) =>
        type is WitTypeReference.Defined defined
        && Types[defined.Id].Kind is { ValueKind: JsonValueKind.Object } definition
        && definition.TryGetProperty(kind, out var found)
            ? found
            : null;

    /// <summary>The name of a member with a value of the type, which may be left out if the value is an option.</summary>
    public string Member(string name, WitTypeReference type) => Find(type, "option") is null ? name : name + "?";
}
