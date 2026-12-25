// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface IEarliestReturnFinder
{
    // For each instruction, the first instruction, by index, that control may go to from one after it other than by
    // running on; int.MaxValue for none. What follows a loop runs again ahead of it only through one at or before its jump.
    int[] Find(MethodBranchLayout layout, ImmutableArray<CilExceptionRegion> regions);
}
