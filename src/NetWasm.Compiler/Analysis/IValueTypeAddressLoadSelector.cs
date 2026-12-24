// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IValueTypeAddressLoadSelector
{
    // The load of the address of a value type that stands in for the load of the value, where the instruction loads a local
    // or an argument of a value type; null where it loads anything else.
    CilOperation? Select(CilMethodBody body, CilInstruction instruction);
}
