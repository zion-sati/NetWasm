// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Hosting.Generator.WasiTypes;

internal interface IWasiTypeBodyWriter
{
    /// <param name="definition">The type to write out.</param>
    /// <param name="scope">The document's types and the declared interfaces.</param>
    /// <param name="expressions">Writes the types the definition is made of.</param>
    string Write(WitTypeDefinition definition, WasiTypeScope scope, IWasiTypeExpressionWriter expressions);
}
