// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

internal sealed class ResultTypeKindWriter : IWasiTypeKindWriter
{
    public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(types);
        string Case(string tag)
        {
            var value = definition.GetProperty(tag);
            if (value.ValueKind == JsonValueKind.Null) return $"{{ tag: \"{tag}\"; val?: void }}";
            var type = WitTypeElement.Decode(value);
            return $"{{ tag: \"{tag}\"; {scope.Member("val", type)}: {types.Write(type, scope)} }}";
        }
        return $"{Case("ok")} | {Case("err")}";
    }
}
