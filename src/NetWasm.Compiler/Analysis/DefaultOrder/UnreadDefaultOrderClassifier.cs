// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DefaultOrder;

// The classifier of a compile that makes no known-argument copies, as one that analyzes each method alone (None and O0)
// does not: it reads no comparison, so every sort keeps the comparison it is given and its code depends on no other
// method's IL, as the early cutoff requires.
internal sealed class UnreadDefaultOrderClassifier : IDefaultOrderClassifier
{
    public bool OrdersAsDefault(MethodInstanceModel comparison, int first, CliTypeIdentity element)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(element);
        return false;
    }
}
