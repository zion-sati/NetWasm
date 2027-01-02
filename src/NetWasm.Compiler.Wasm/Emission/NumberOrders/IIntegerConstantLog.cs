// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.NumberOrders;

internal interface IIntegerConstantLog
{
    // The next integer constant a method's body holds, and what it is made of if it has numbers of the program in it.
    void Add(NumberConstant? number);
}
