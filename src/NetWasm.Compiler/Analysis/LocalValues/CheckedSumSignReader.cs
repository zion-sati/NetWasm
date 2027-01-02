// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// Reads `x = checked(y + 5)` as `x = y + 5` as well: the store only runs where the addition fit. What it finds says what a local
// holds; the store itself has to stay, as its addition may throw. An unsigned sum that fits may lie past what the local's sign allows.
internal sealed class CheckedSumSignReader(ISumSignReader plain) : ISumSignReader
{
    private readonly ISumSignReader _plain = plain ?? throw new ArgumentNullException(nameof(plain));

    public int? Read(CilOperation operation) => operation switch
    {
        CilOperation.AddChecked => 1,
        CilOperation.SubtractChecked => -1,
        _ => _plain.Read(operation),
    };
}
