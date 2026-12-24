// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

internal sealed class EnumTypeKindWriter : IWasiTypeKindWriter
{
    public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types) => string.Join(
        " | ", definition.GetProperty("cases").EnumerateArray().Select(name => $"\"{name.GetProperty("name").GetString()}\""));
}
