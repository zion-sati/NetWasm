// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal interface IQueryPromiseReader
{
    // Which of the queries, given by the lines whose objects are each one's, may gain once the opened body is fused.
    ImmutableArray<bool> Read(CilMethodBody body, CilMethodBody opened, ImmutableArray<ImmutableHashSet<int>> owners);
}
