// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

internal sealed class VariantTypeKindWriter : IWasiTypeKindWriter
{
    public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(types);
        return string.Join(" | ", definition.GetProperty("cases").EnumerateArray().Select(item =>
        {
            var tag = $"tag: \"{item.GetProperty("name").GetString()}\"";
            var value = item.GetProperty("type");
            if (value.ValueKind == JsonValueKind.Null) return $"{{ {tag} }}";
            var type = WitTypeElement.Decode(value);
            return $"{{ {tag}; {scope.Member("val", type)}: {types.Write(type, scope)} }}";
        }));
    }
}
