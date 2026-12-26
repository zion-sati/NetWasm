// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

internal sealed class RecordTypeKindWriter : IWasiTypeKindWriter
{
    public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(types);
        var fields = definition.GetProperty("fields").EnumerateArray().Select(field =>
        {
            var type = WitTypeElement.Decode(field.GetProperty("type"));
            var name = WitTypeScriptName.Camel(field.GetProperty("name").GetString()!);
            return $"{scope.Member(name, type)}: {types.Write(type, scope)}";
        });
        return $"{{ {string.Join("; ", fields)} }}";
    }
}
