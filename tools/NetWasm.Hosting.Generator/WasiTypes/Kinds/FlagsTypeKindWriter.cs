// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

/// <summary>An object of booleans, where a name left out is false.</summary>
internal sealed class FlagsTypeKindWriter : IWasiTypeKindWriter
{
    public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types)
    {
        var flags = definition.GetProperty("flags").EnumerateArray().Select(flag =>
            $"{WitTypeScriptName.Camel(flag.GetProperty("name").GetString()!)}?: boolean");
        return $"{{ {string.Join("; ", flags)} }}";
    }
}
