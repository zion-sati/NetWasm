// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

// The index a local or argument holds is below, compared as unsigned, the length of the array another holds: the array
// is not null, and 0 <= index < its length.
internal readonly record struct ArrayIndexBound(Slot Array, Slot Index);

internal interface IArrayIndexBoundsAnalysis
{
    // The bounds that hold where each of the given instructions starts, on every path to it. An instruction in a block
    // the method never reaches has none.
    IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> BoundsAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets);
}
