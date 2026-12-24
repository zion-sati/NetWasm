// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace NetWasm.Hosting.Generator.WasiTypes.Kinds;

internal interface IWasiTypeKindWriter
{
    /// <param name="definition">What the WIT JSON has for the kind.</param>
    /// <param name="scope">The document's types and the declared interfaces.</param>
    /// <param name="types">Writes the types the definition is made of.</param>
    string Write(JsonElement definition, WasiTypeScope scope, IWasiTypeExpressionWriter types);
}
