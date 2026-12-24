// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Initialization;

internal interface IUnassignedLocalFinder
{
    // The callee's locals, by index, that some path from its entry may read before it writes them.
    ImmutableArray<int> Find(CilMethodBody body);
}
