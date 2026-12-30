// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.ReusedLocals;

internal interface IObjectStoreFinder
{
    // The stores of locals, by their indexes, whose value is a new object or may be one that another local holds.
    IReadOnlySet<int> Find(CilMethodBody body, IReadOnlyDictionary<int, LocalUses> uses);
}
