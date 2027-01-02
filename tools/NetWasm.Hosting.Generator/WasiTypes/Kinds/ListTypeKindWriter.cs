// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

internal sealed class ListTypeKindWriter : IWasiTypeKindWriter
{
    private static readonly WitTypeReference Byte = new WitTypeReference.Primitive("u8");

    public string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types)
    {
        ArgumentNullException.ThrowIfNull(types);
        var item = WitTypeElement.Decode(definition);
        return item == Byte ? "Uint8Array" : $"Array<{types.Write(item, scope)}>";
    }
}
