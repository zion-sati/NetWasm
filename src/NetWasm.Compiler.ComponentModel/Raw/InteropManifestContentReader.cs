// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace NetWasm.Compiler.ComponentModel.Raw;

// The C# compiler states what may be null for a type or for its members, so an edit that adds a method can change what it
// states for the others. It changes no JavaScript.
public sealed class InteropManifestContentReader : IInteropManifestContentReader
{
    private static readonly FrozenSet<string> TypesOnly =
        new[] { "nonNullableParameters", "nonNullableResult" }.ToFrozenSet(StringComparer.Ordinal);

    public byte[] Read(string manifestPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(manifestPath));
        using var content = new MemoryStream();
        using (var json = new Utf8JsonWriter(content)) Copy(manifest.RootElement, json);
        return content.ToArray();
    }

    private static void Copy(JsonElement value, Utf8JsonWriter json)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                json.WriteStartObject();
                foreach (var member in value.EnumerateObject().Where(member => !TypesOnly.Contains(member.Name)))
                {
                    json.WritePropertyName(member.Name);
                    Copy(member.Value, json);
                }
                json.WriteEndObject();
                break;
            case JsonValueKind.Array:
                json.WriteStartArray();
                foreach (var item in value.EnumerateArray()) Copy(item, json);
                json.WriteEndArray();
                break;
            default:
                value.WriteTo(json);
                break;
        }
    }
}
