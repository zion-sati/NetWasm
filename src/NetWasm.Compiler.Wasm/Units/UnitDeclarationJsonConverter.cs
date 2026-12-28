// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>For the ledger of the edits, which holds the few that edits brought: each as bytes of its own.</summary>
internal sealed class UnitDeclarationJsonConverter : JsonConverter<UnitDeclaration>
{
    public override UnitDeclaration Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        UnitDeclarationCodec.Decode(reader.GetBytesFromBase64());

    public override void Write(Utf8JsonWriter writer, UnitDeclaration value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        var bytes = UnitModelWriter.Rent();
        try
        {
            UnitDeclarationCodec.Write(bytes, value);
            writer.WriteBase64StringValue(bytes.ToArray());
        }
        finally
        {
            UnitModelWriter.Return(bytes);
        }
    }
}
