// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

/// <summary>Decodes a type in the WIT JSON: a primitive's name or a definition's id.</summary>
internal static class WitTypeElement
{
    public static WitTypeReference Decode(JsonElement type) => type.ValueKind == JsonValueKind.String
        ? new WitTypeReference.Primitive(type.GetString()!)
        : new WitTypeReference.Defined(type.GetInt32());
}
