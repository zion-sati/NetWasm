// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

internal sealed class PlainSumSignReader : ISumSignReader
{
    public int? Read(CilOperation operation) => operation switch
    {
        CilOperation.Add => 1,
        CilOperation.Subtract => -1,
        _ => null,
    };
}
