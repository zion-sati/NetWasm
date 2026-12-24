// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayIndexBoundProjector
{
    // The bounds that hold where each of the given instructions starts: those that hold where its block starts, less the
    // bounds on a slot once an earlier instruction of the block stores it. Only reached blocks' instructions count.
    IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Project(
        IReadOnlyList<BasicBlock> reached,
        IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> entries,
        IReadOnlySet<int> offsets);
}
