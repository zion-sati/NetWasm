// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Hosting.Generator.WasiTypes;

internal interface IWasiTypeExpressionWriter
{
    string Write(WitTypeReference type, WasiTypeScope scope);
}
