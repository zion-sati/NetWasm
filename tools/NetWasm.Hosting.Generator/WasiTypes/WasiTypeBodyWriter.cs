// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Frozen;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Hosting.Generator.WasiTypes.Kinds;

namespace NetWasm.Hosting.Generator.WasiTypes;

/// <summary>Writes a definition with the writer of its WIT kind.</summary>
internal sealed class WasiTypeBodyWriter : IWasiTypeBodyWriter
{
    private readonly FrozenDictionary<string, IWasiTypeKindWriter> _kinds;

    public WasiTypeBodyWriter(FrozenDictionary<string, IWasiTypeKindWriter> kinds) =>
        _kinds = kinds ?? throw new ArgumentNullException(nameof(kinds));

    public string Write(WitTypeDefinition definition, WasiTypeScope scope, IWasiTypeExpressionWriter expressions)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(expressions);
        var kind = definition.Kind.ValueKind == JsonValueKind.Object
            ? definition.Kind.EnumerateObject().First()
            : throw Unwritten(definition.Kind.ToString());
        return _kinds.TryGetValue(kind.Name, out var writer)
            ? writer.Write(kind.Value, scope, expressions)
            : throw Unwritten(kind.Name);
    }

    private static InvalidDataException Unwritten(string kind) =>
        new($"No TypeScript is written for the WIT type kind '{kind}'.");
}
