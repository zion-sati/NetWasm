// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Diagnostics;

/// <summary>Writes a number as the property that holds it says what it is of: as a number.</summary>
internal sealed class ProgramNumberJsonConverter : JsonConverter<ProgramNumber>
{
    public override ProgramNumber Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        throw new NotSupportedException("The artifacts are not read.");

    public override void Write(Utf8JsonWriter writer, ProgramNumber value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteNumberValue(value.Value);
    }
}
