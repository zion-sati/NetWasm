// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IDecidedBranchFinder
{
    // Where the code from the call at the index goes on, when the feature switches decide the branch after it: the
    // target of a taken branch, or the instruction after one that falls through. Null where they do not.
    int? Find(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int index);
}
