// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.ReusedLocals;

internal interface IStoreWebFinder
{
    // Each store of the local is in one web, and each load that a path reaches is in its stores'.
    IReadOnlyList<StoreWeb> Find(
        ImmutableArray<CilInstruction> instructions, LocalUses use, IReadOnlyDictionary<int, ImmutableArray<int>> reaching);
}
