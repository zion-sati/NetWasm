// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A type by its whole identity, as units write it: an instantiation or an array has no definition of its own to be named by.
internal sealed class TypeIdentityJsonConverter : JsonConverter<CliTypeIdentity>
{
    public override CliTypeIdentity Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        new UnitModelReader(reader.GetBytesFromBase64(), new NoMethods(), new NoFields()).Type() ?? throw new JsonException("The type is missing.");

    public override void Write(Utf8JsonWriter writer, CliTypeIdentity value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        var units = UnitModelWriter.Rent();
        try
        {
            units.Type(value);
            writer.WriteBase64StringValue(units.ToArray());
        }
        finally
        {
            UnitModelWriter.Return(units);
        }
    }
}
