// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal interface IPathCopier
{
    // The body where the new object's path has a copy of its own of the instructions from the join to the end, and goes on
    // there as the others do. Each of the locals given is another one in the copy, so that it holds the values of one path.
    CilMethodBody Copy(CilMethodBody body, JoinedAllocation allocation, int end, ImmutableArray<int> own);
}
