// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

/// <summary>For a compile that keeps no compiled methods.</summary>
internal sealed class NoIntegerConstantLog : IIntegerConstantLog
{
    public void Add(NumberConstant? number)
    {
    }
}
