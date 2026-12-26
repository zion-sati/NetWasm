// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

internal sealed class FutureTypeKindWriter : IWasiTypeKindWriter
{
    public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(types);
        var value = types.Write(WitTypeElement.Decode(definition), scope);
        return scope.Given ? $"Promise<{value}>" : $"{value} | Promise<{value}>";
    }
}
