// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

/// <summary>An owned or a borrowed handle, which is the resource's object either way.</summary>
internal sealed class HandleTypeKindWriter : IWasiTypeKindWriter
{
    public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types)
    {
        ArgumentNullException.ThrowIfNull(types);
        return types.Write(WitTypeElement.Decode(definition.EnumerateObject().Single().Value), scope);
    }
}
