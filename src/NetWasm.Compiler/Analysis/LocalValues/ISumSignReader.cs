// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

internal interface ISumSignReader
{
    // 1 for an operation that adds its second value to its first, -1 for one that takes it away, null for any other.
    int? Read(CilOperation operation);
}
